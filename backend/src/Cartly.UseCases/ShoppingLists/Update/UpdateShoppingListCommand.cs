using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Update;

/// <summary>
/// Changes a list's name and store, like a PATCH: a field left null keeps its value, and
/// <paramref name="ClearStore"/> removes the store.
/// </summary>
/// <param name="ExpectedVersion">From <c>If-Match</c>: when sent and stale, nothing changes (412).</param>
public record UpdateShoppingListCommand(
    ShoppingListId Id,
    uint? ExpectedVersion,
    ShoppingListName? Name,
    StoreName? Store,
    bool ClearStore
) : ICommand<Result<ShoppingListDto>>;
