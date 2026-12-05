namespace Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

/// <summary>
/// A list with its items and members, always tracked: reads and writes load it the same way, and
/// writes change it through its methods and save.
/// </summary>
public class ShoppingListByIdSpecification : SingleResultSpecification<ShoppingList>
{
    public ShoppingListByIdSpecification(ShoppingListId id)
    {
        Query
            .Where(list => list.Id == id)
            .Include(list => list.Items)
            .Include(list => list.Members);
    }
}
