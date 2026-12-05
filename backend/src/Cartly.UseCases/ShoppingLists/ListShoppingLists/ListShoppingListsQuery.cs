using Cartly.UseCases.Constants;

namespace Cartly.UseCases.ShoppingLists.ListShoppingLists;

/// <summary>A page of the caller's lists. Not cached: the answer depends on who is asking.</summary>
public record ListShoppingListsQuery(
    int? Page = 1,
    int? PerPage = PaginationConstants.DefaultPageSize
) : IQuery<Result<PagedResult<ShoppingListSummaryDto>>>
{
    public int EffectivePage => Page ?? 1;

    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;
}
