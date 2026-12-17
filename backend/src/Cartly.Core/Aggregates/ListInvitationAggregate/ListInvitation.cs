using Ardalis.GuardClauses;
using Cartly.Core.Aggregates.ListInvitationAggregate.Events;
using Cartly.Core.Aggregates.ListInvitationAggregate.Exceptions;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate;

/// <summary>
/// An invitation to a shopping list, by email (single use, bound to that address) or by a link
/// (up to <see cref="MaxUses"/> people). It keeps only its token's hash, so a database leak
/// doesn't leak working invitations; making the token and hashing it is the use case's job
/// (a keyed hash through UseCases' <c>ITokenHasher</c>), and the token itself is shown once,
/// when it's made.
/// Its version (<see cref="Version"/>, raised on each save that uses or revokes it) makes two
/// people racing for the last use of a token conflict, so it's never used more than
/// <see cref="MaxUses"/> times (ADRs 021 and 024).
/// </summary>
public class ListInvitation
    : EntityBase<ListInvitation, ListInvitationId>,
        IAggregateRoot,
        IHasOptimisticLock
{
    public const int MaxOpenPerList = 20;
    public const int MaxUsesLimit = 20;
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromDays(7);
    public static readonly TimeSpan MaxLifetime = TimeSpan.FromDays(30);

    // For EF Core.
    private ListInvitation() { }

    public ShoppingListId ShoppingListId { get; private set; }

    public UserId InvitedBy { get; private set; }

    /// <summary>For an email invitation, the only address that may accept it.</summary>
    public EmailAddress? InviteeEmail { get; private set; }

    public byte[] TokenHash { get; private set; } = [];

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public int MaxUses { get; private set; }

    public int Uses { get; private set; }

    public DateTimeOffset? RevokedAtUtc { get; private set; }

    /// <summary>The aggregate's version (ADR 024), raised on each save that changes it.</summary>
    public int Version { get; private set; } = 1;

    /// <summary>
    /// A new invitation, found later by <paramref name="tokenHash"/>. An email invitation is
    /// single use. It raises <see cref="ListInvitationCreatedEvent"/>, the only place
    /// <paramref name="token"/> goes: the invitation itself never keeps it.
    /// </summary>
    /// <exception cref="InvitationLifetimeOutOfRangeException">The lifetime is out of range.</exception>
    /// <exception cref="InvitationUsesOutOfRangeException">The number of uses is out of range.</exception>
    public static ListInvitation Create(
        string token,
        byte[] tokenHash,
        ShoppingListId listId,
        UserId invitedBy,
        EmailAddress? inviteeEmail,
        TimeSpan? lifetime,
        int? maxUses,
        DateTimeOffset now
    )
    {
        Guard.Against.NullOrEmpty(token);
        Guard.Against.NullOrEmpty(tokenHash);

        var validFor = lifetime ?? DefaultLifetime;
        if (validFor <= TimeSpan.Zero || validFor > MaxLifetime)
        {
            throw new InvitationLifetimeOutOfRangeException();
        }

        var uses = inviteeEmail is null ? maxUses ?? 1 : 1;
        if (uses is < 1 or > MaxUsesLimit)
        {
            throw new InvitationUsesOutOfRangeException();
        }

        var invitation = new ListInvitation
        {
            Id = ListInvitationId.New(),
            ShoppingListId = listId,
            InvitedBy = invitedBy,
            InviteeEmail = inviteeEmail,
            TokenHash = tokenHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = now + validFor,
            MaxUses = uses,
        };
        invitation.RegisterDomainEvent(
            new ListInvitationCreatedEvent(
                invitation.Id,
                listId,
                invitedBy,
                inviteeEmail,
                token,
                invitation.ExpiresAtUtc
            )
        );
        return invitation;
    }

    public bool IsOpen(DateTimeOffset now) =>
        RevokedAtUtc is null && now < ExpiresAtUtc && Uses < MaxUses;

    /// <summary>Whether <paramref name="email"/> may accept it: any address for a link, the invitee's for an email.</summary>
    public bool AllowsEmail(EmailAddress? email) => InviteeEmail is null || InviteeEmail == email;

    /// <summary>Uses the invitation once; one that's no longer open throws <see cref="InvitationNotUsableException"/>.</summary>
    public void Use(DateTimeOffset now)
    {
        if (!IsOpen(now))
        {
            throw new InvitationNotUsableException();
        }
        Uses++;
    }

    /// <summary>Stops the invitation working at once. Revoking it again changes nothing.</summary>
    public void Revoke(DateTimeOffset now) => RevokedAtUtc ??= now;
}
