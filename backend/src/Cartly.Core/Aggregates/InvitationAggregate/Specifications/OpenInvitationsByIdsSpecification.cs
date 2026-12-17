namespace Cartly.Core.Aggregates.InvitationAggregate.Specifications;

/// <summary>The given invitations that can still be used, newest first. Read-only.</summary>
public class OpenInvitationsByIdsSpecification : Specification<Invitation>
{
    public OpenInvitationsByIdsSpecification(
        IReadOnlyCollection<InvitationId> ids,
        DateTimeOffset now
    ) =>
        Query
            .Where(invitation =>
                ids.Contains(invitation.Id)
                && invitation.RevokedAtUtc == null
                && invitation.ExpiresAtUtc > now
                && invitation.Uses < invitation.MaxUses
            )
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .AsNoTracking();
}
