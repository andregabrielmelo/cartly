using Cartly.UseCases.Sorting;

namespace Cartly.UseCases.ShoppingLists.ListShoppingLists;

/// <summary>The lists a user can see, with their totals. Implemented in Infrastructure.</summary>
public interface IListShoppingListsQueryService
{
    /// <summary>
    /// A page of the lists <paramref name="userId"/> owns or is a member of whose name or store
    /// contains <paramref name="search"/> (ignoring case and accents; every list when it's
    /// empty), in <paramref name="sort"/>'s order, then by id.
    /// </summary>
    Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        int page,
        int perPage,
        SortOrder<ShoppingListSortField> sort,
        string search,
        CancellationToken cancellationToken
    );
}
