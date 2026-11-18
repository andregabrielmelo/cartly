using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists.Create;

/// <summary>Creates an active list owned by the caller, in <paramref name="Currency"/> or the default one.</summary>
public record CreateShoppingListCommand(
    ShoppingListName Name,
    Currency? Currency,
    StoreName? Store,
    decimal? Budget
) : ICommand<Result<ShoppingListDto>>;
