namespace Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

/// <summary>
/// A list with its members and invitations but not its items, tracked: for the use cases about
/// who's on the list. The others load it with <see cref="ShoppingListByIdSpecification"/>, which
/// leaves the invitations out.
/// </summary>
public class ShoppingListWithInvitationsSpecification : SingleResultSpecification<ShoppingList>
{
    public ShoppingListWithInvitationsSpecification(ShoppingListId id) =>
        Query
            .Where(list => list.Id == id)
            .Include(list => list.Members)
            .Include(list => list.Invitations);
}
