namespace Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

/// <summary>
/// The list that has an item with the given id, whichever list it is. An item's id is its key
/// across every list, so this finds out whether an id a client made is already used.
/// </summary>
public class ShoppingListByItemIdSpecification : Specification<ShoppingList>
{
    public ShoppingListByItemIdSpecification(ShoppingListItemId itemId)
    {
        Query.Where(list => list.Items.Any(item => item.Id == itemId)).AsNoTracking();
    }
}
