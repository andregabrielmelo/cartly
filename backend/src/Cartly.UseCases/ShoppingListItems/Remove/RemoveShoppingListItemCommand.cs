using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListItems.Remove;

/// <summary>Removes an item from an active list; removing one that's already gone succeeds.</summary>
public record RemoveShoppingListItemCommand(ShoppingListId ListId, ShoppingListItemId ItemId)
    : ICommand<Result<ShoppingListDto>>;
