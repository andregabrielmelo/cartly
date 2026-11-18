using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;

/// <summary>A list's invitations that can still be used, newest first.</summary>
public class OpenInvitationsForListSpecification : Specification<ListInvitation>
{
    public OpenInvitationsForListSpecification(ShoppingListId listId, DateTimeOffset now) =>
        Query
            .Where(invitation =>
                invitation.ShoppingListId == listId
                && invitation.RevokedAtUtc == null
                && invitation.ExpiresAtUtc > now
                && invitation.Uses < invitation.MaxUses
            )
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .AsNoTracking();
}
