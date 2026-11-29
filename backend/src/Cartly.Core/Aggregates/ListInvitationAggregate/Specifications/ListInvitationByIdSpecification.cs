using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.Core.Aggregates.ListInvitationAggregate.Specifications;

/// <summary>One of a list's invitations, tracked for a revoke.</summary>
public class ListInvitationByIdSpecification : SingleResultSpecification<ListInvitation>
{
    public ListInvitationByIdSpecification(ShoppingListId listId, ListInvitationId id) =>
        Query.Where(invitation => invitation.Id == id && invitation.ShoppingListId == listId);
}
