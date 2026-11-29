using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists.Update;

/// <summary>
/// Changes a list's name, store, currency and budget, like a PATCH: a field left null keeps its
/// value, and the <c>Clear*</c> flags remove the store or the budget. A currency change applies
/// before the budget, so both can change together.
/// </summary>
/// <param name="ExpectedVersion">From <c>If-Match</c>: when sent and stale, nothing changes (412).</param>
public record UpdateShoppingListCommand(
    ShoppingListId Id,
    uint? ExpectedVersion,
    ShoppingListName? Name,
    StoreName? Store,
    bool ClearStore,
    Currency? Currency,
    decimal? Budget,
    bool ClearBudget
) : ICommand<Result<ShoppingListDto>>;
