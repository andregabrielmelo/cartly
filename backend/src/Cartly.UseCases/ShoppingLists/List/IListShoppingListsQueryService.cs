using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists.List;

/// <summary>The lists a user can see, with their totals. Implemented in Infrastructure.</summary>
public interface IListShoppingListsQueryService
{
    /// <summary>
    /// A page of the lists <paramref name="userId"/> owns or is a member of, most recently
    /// changed first.
    /// </summary>
    Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        int page,
        int perPage,
        CancellationToken cancellationToken
    );
}
