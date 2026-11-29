using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Create;

/// <summary>Creates a list owned by the caller, in the default currency (<see cref="ShoppingListSettings"/>).</summary>
public record CreateShoppingListCommand(ShoppingListName Name, StoreName? Store)
    : ICommand<Result<ShoppingListDto>>;
