using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.ListInvitationAggregate.Errors;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate;

/// <summary>
/// An invitation to a shopping list, by email (single use, bound to that address) or by a link
/// (up to <see cref="MaxUses"/> people). It keeps only its token's hash, so a database leak
/// doesn't leak working invitations; making the token and hashing it is the use case's job
/// (UseCases' <c>InvitationTokens</c>), and the token itself is shown once, when it's made.
/// Its version (<see cref="Version"/>, increased by each use and by revoking it) makes two people
/// racing for the last use of a token conflict, so it's never used more than
/// <see cref="MaxUses"/> times (ADRs 021 and 024).
/// </summary>
public class ListInvitation
    : EntityBase<ListInvitation, ListInvitationId>,
        IAggregateRoot,
        IOptimisticLock
{
    public const int MaxOpenPerList = 20;
    public const int MaxUsesLimit = 20;
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(30);

    // For EF Core.
    private ListInvitation() { }

    public ShoppingListId ShoppingListId { get; private set; }

    public UserId InvitedBy { get; private set; }

    /// <summary>For an email invitation, the only address that may accept it (lower-cased).</summary>
    public string? InviteeEmail { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public int MaxUses { get; private set; }

    public int Uses { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    /// <summary>The aggregate's version (ADR 024).</summary>
    public int Version { get; private set; } = 1;

    /// <summary>
    /// A new invitation, found later by <paramref name="tokenHash"/>. An email invitation is
    /// single use.
    /// </summary>
    public static Result<ListInvitation> Create(
        byte[] tokenHash,
        ShoppingListId listId,
        UserId invitedBy,
        EmailAddress? inviteeEmail,
        TimeSpan? lifetime,
        int? maxUses,
        DateTimeOffset now
    )
    {
        Guard.Against.NullOrEmpty(tokenHash);

        var validFor = lifetime ?? DefaultLifetime;
        if (validFor <= TimeSpan.Zero || validFor > MaxLifetime)
        {
            return Result<ListInvitation>.Invalid(
                new ValidationError("expiresInDays", "An invitation lasts from 1 to 30 days.")
            );
        }

        var uses = inviteeEmail is null ? maxUses ?? 1 : 1;
        if (uses is < 1 or > MaxUsesLimit)
        {
            return Result<ListInvitation>.Invalid(
                new ValidationError(
                    "maxUses",
                    $"An invitation can be used from 1 to {MaxUsesLimit} times."
                )
            );
        }

        return new ListInvitation
        {
            Id = ListInvitationId.New(),
            ShoppingListId = listId,
            InvitedBy = invitedBy,
            InviteeEmail = inviteeEmail?.Value,
            TokenHash = tokenHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = now + validFor,
            MaxUses = uses,
        };
    }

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
        IncreaseVersion();
        return Result.Success();
    }

    /// <summary>Makes the invitation unusable at once. Idempotent.</summary>
    /// <summary>Stops the invitation working. Revoking it again changes nothing.</summary>
    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAtUtc is not null)
        {
            return;
        }
        RevokedAtUtc = now;
        IncreaseVersion();
    }

    /// <inheritdoc />
    /// <remarks>
    /// Called by every method here that changes the aggregate, after the change, and only when
    /// something actually changed: an idempotent repeat leaves the version alone (ADR 024).
    /// </remarks>
    public void IncreaseVersion() => Version++;
}
