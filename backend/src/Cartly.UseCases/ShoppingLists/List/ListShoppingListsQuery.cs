using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Constants;

namespace Cartly.UseCases.ShoppingLists.List;

/// <summary>
/// A page of the caller's lists in one status; the Completed ones are the history. Not cached:
/// the answer depends on who is asking.
/// </summary>
public record ListShoppingListsQuery(
    ShoppingListStatus Status,
    ListOwnership Ownership = ListOwnership.All,
    int? Page = 1,
    int? PerPage = PaginationConstants.DefaultPageSize
) : IQuery<Result<PagedResult<ShoppingListSummaryDto>>>
{
    public int EffectivePage => Page ?? 1;

    public int EffectivePerPage => PerPage ?? PaginationConstants.DefaultPageSize;
}
