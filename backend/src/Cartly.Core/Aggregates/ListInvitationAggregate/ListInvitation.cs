using System.Security.Cryptography;
using System.Text;
using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate;

/// <summary>
/// An invitation to a shopping list, by email (single use, bound to that address) or by a link
/// (up to <see cref="MaxUses"/> people). Its token is 32 random bytes, shown once when it's made;
/// only the token's SHA-256 hash is kept, so a database leak doesn't leak working invitations.
/// The row version (<see cref="Version"/>) makes two people racing for the last use of a token
/// conflict, so it's never used more than <see cref="MaxUses"/> times (ADR 021).
/// </summary>
public class ListInvitation : EntityBase<ListInvitation, ListInvitationId>, IAggregateRoot
{
    public const int TokenBytes = 32;
    public const int MaxOpenPerList = 20;
    public const int MaxUsesLimit = 20;
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(30);

    // For EF Core.
    private ListInvitation() { }

    public ShoppingListId ShoppingListId { get; private set; }

    public UserId InvitedBy { get; private set; }

    public ShoppingListRole Role { get; private set; } = ShoppingListRole.Viewer;

    /// <summary>For an email invitation, the only address that may accept it (lower-cased).</summary>
    public string? InviteeEmail { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public int MaxUses { get; private set; }

    public int Uses { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    public uint Version { get; private set; }

    /// <summary>
    /// A new invitation, and its token: the only time the token exists outside the link. An
    /// email invitation is single use.
    /// </summary>
    public static Result<(ListInvitation Invitation, string Token)> Create(
        ShoppingListId listId,
        UserId invitedBy,
        ShoppingListRole role,
        EmailAddress? inviteeEmail,
        TimeSpan? lifetime,
        int? maxUses,
        DateTimeOffset now
    )
    {
        Guard.Against.EnumOutOfRange(role);
        if (!role.IsMemberRole)
        {
            return ListInvitationErrors.NotAMemberRole;
        }
        var validFor = lifetime ?? DefaultLifetime;
        if (validFor <= TimeSpan.Zero || validFor > MaxLifetime)
        {
            return Invalid("expiresInDays", "An invitation lasts from 1 to 30 days.");
        }
        var uses = inviteeEmail is null ? maxUses ?? 1 : 1;
        if (uses is < 1 or > MaxUsesLimit)
        {
            return Invalid("maxUses", $"An invitation can be used from 1 to {MaxUsesLimit} times.");
        }

        var token = Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));
        var invitation = new ListInvitation
        {
            Id = ListInvitationId.New(),
            ShoppingListId = listId,
            InvitedBy = invitedBy,
            Role = role,
            InviteeEmail = inviteeEmail?.Value,
            TokenHash = HashToken(token),
            CreatedAtUtc = now,
            ExpiresAtUtc = now + validFor,
            MaxUses = uses,
        };
        return (invitation, token);
    }

    public static byte[] HashToken(string token) =>
        SHA256.HashData(Encoding.UTF8.GetBytes(Guard.Against.Null(token)));

    public bool IsOpen(DateTimeOffset now) =>
        RevokedAtUtc is null && now < ExpiresAtUtc && Uses < MaxUses;

    /// <summary>Whether <paramref name="email"/> may accept it: any address for a link, the invitee's for an email.</summary>
    public bool AllowsEmail(EmailAddress? email) =>
        InviteeEmail is null
        || (
            email is not null && string.Equals(email.Value, InviteeEmail, StringComparison.Ordinal)
        );

    /// <summary>Uses the invitation once; one that's no longer open is <c>NotFound</c>.</summary>
    public Result Use(DateTimeOffset now)
    {
        if (!IsOpen(now))
        {
            return ListInvitationErrors.NotUsable;
        }
        Uses++;
        return Result.Success();
    }

    /// <summary>Makes the invitation unusable at once. Idempotent.</summary>
    public void Revoke(DateTimeOffset now) => RevokedAtUtc ??= now;

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static Result<(ListInvitation, string)> Invalid(string field, string message) =>
        Result<(ListInvitation, string)>.Invalid(new ValidationError(field, message));
}
