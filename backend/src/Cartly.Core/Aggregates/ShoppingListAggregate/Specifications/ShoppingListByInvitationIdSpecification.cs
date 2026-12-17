using Cartly.Core.Aggregates.InvitationAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

/// <summary>The list an invitation opens, without its items or people. Read-only.</summary>
public class ShoppingListByInvitationIdSpecification : SingleResultSpecification<ShoppingList>
{
    public ShoppingListByInvitationIdSpecification(InvitationId invitationId) =>
        Query
            .Where(list =>
                list.Invitations.Any(invitation => invitation.InvitationId == invitationId)
            )
            .AsNoTracking();
}
