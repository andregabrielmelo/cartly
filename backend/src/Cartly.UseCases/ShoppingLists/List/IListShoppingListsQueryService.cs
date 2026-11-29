using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.UserAggregate;

namespace Cartly.UseCases.ShoppingLists.List;

/// <summary>The lists a user can see in one status, with their totals. Implemented in Infrastructure.</summary>
public interface IListShoppingListsQueryService
{
    /// <summary>
    /// A page of the lists <paramref name="userId"/> owns or is a member of (as
    /// <paramref name="ownership"/> filters), in <paramref name="status"/>:
    /// completed ones by the day they were shopped, newest first; the others by their last change.
    /// </summary>
    Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        UserId userId,
        ShoppingListStatus status,
        ListOwnership ownership,
        int page,
        int perPage,
        CancellationToken cancellationToken
    );
}

/// <summary>Which of the lists a user can access: theirs, the ones shared with them, or both.</summary>
public enum ListOwnership
{
    All,
    Mine,
    Shared,
}
