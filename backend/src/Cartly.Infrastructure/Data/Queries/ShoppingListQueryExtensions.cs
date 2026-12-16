using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.UseCases.Sorting;

namespace Cartly.Infrastructure.Data.Queries;

/// <summary>Query steps over shopping lists that any query service can reuse.</summary>
internal static class ShoppingListQueryExtensions
{
    /// <summary>
    /// The lists in <paramref name="sort"/>'s order, ending with the id so pages are stable.
    /// Lists without a store come last either way. Totals aren't sortable: lists can be in
    /// different currencies (TODO.md).
    /// </summary>
    public static IOrderedQueryable<ShoppingList> ApplyOrdering(
        this IQueryable<ShoppingList> lists,
        SortOrder<ShoppingListSortField> sort
    )
    {
        var ordered = sort.Field switch
        {
            ShoppingListSortField.Name => sort.Descending
                ? lists.OrderByDescending(list => list.Name)
                : lists.OrderBy(list => list.Name),
            ShoppingListSortField.Store => sort.Descending
                ? lists.OrderBy(list => list.Store == null).ThenByDescending(list => list.Store)
                : lists.OrderBy(list => list.Store == null).ThenBy(list => list.Store),
            ShoppingListSortField.Updated => sort.Descending
                ? lists.OrderByDescending(list => list.UpdatedAtUtc)
                : lists.OrderBy(list => list.UpdatedAtUtc),
            // Only a bug reaches this: the endpoint accepts only the enum's names.
            _ => throw new ArgumentOutOfRangeException(
                nameof(sort),
                sort.Field,
                "Unknown sort field."
            ),
        };
        return ordered.ThenBy(list => list.Id);
    }
}
