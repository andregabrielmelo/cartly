using Cartly.Core.Aggregates.InvitationAggregate;

namespace Cartly.Core.Aggregates.ShoppingListAggregate;

/// <summary>
/// An invitation to the list. The invitation itself (its token, expiry and uses) is its own
/// aggregate; this only says which list it opens (ADR 047).
/// </summary>
public class ShoppingListInvitation
{
    // For EF Core.
    private ShoppingListInvitation() { }

    internal ShoppingListInvitation(ShoppingListId listId, InvitationId invitationId)
    {
        ShoppingListId = listId;
        InvitationId = invitationId;
    }

    public ShoppingListId ShoppingListId { get; private set; }

    public InvitationId InvitationId { get; private set; }
}
