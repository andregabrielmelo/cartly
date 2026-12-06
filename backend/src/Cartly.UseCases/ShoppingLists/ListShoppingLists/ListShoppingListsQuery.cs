using Cartly.UseCases.Constants;
using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.ShoppingLists.ListShoppingLists;

/// <summary>
/// A page of the caller's lists, sorted (most recently changed first when no order is given) and
/// optionally searched by name and store. Not cached: the answer depends on who is asking.
/// </summary>
public record ListShoppingListsQuery(
    int? Page = 1,
    int? PerPage = PaginationConstants.DefaultPageSize,
    SortOrder<ShoppingListSortField>? Sort = null,
    string? Search = null
) : IQuery<Result<PagedResult<ShoppingListSummaryDto>>>
{
    public int EffectivePage => Page ?? 1;

    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;

    /// <summary>The order asked for, or the most recently changed first.</summary>
    public SortOrder<ShoppingListSortField> EffectiveSort =>
        Sort ?? new(ShoppingListSortField.Updated, Descending: true);

    /// <summary>The search text, trimmed, or empty for none.</summary>
    public string EffectiveSearch => Search?.Trim() ?? string.Empty;
}
