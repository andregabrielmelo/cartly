namespace Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;

/// <summary>
/// A list with its items. Tracked for writes, which change it through its methods and save;
/// <paramref name="readOnly"/> lookups skip change tracking.
/// </summary>
public class ShoppingListByIdSpecification : SingleResultSpecification<ShoppingList>
{
    public ShoppingListByIdSpecification(ShoppingListId id, bool readOnly = false)
    {
        Query.Where(list => list.Id == id).Include(list => list.Items);
        if (readOnly)
        {
            Query.AsNoTracking();
        }
    }
}
