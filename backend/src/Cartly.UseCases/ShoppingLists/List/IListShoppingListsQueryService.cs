using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists.List;

/// <summary>The lists a user can see in one status, with their totals. Implemented in Infrastructure.</summary>
public interface IListShoppingListsQueryService
{
    /// <summary>
    /// A page of the lists <paramref name="userId"/> can access in <paramref name="status"/>:
    /// completed ones by the day they were shopped, newest first; the others by their last change.
    /// </summary>
    Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        ListStatus status,
        int page,
        int perPage,
        CancellationToken cancellationToken
    );
}
