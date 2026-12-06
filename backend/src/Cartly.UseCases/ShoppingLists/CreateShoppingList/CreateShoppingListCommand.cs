using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.UseCases.ShoppingLists.CreateShoppingList;

/// <summary>Creates a list owned by the caller, in <paramref name="Currency"/>, fixed from then on.</summary>
public record CreateShoppingListCommand(ShoppingListName Name, StoreName? Store, Currency Currency)
    : ICommand<Result<ShoppingListDto>>;
