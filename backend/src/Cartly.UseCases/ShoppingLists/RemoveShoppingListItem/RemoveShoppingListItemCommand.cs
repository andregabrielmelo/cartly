using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.RemoveShoppingListItem;

/// <summary>Removes an item from an active list; removing one that's already gone succeeds.</summary>
public record RemoveShoppingListItemCommand(ShoppingListId ListId, ShoppingListItemId ItemId)
    : ICommand<Result<ShoppingListDto>>;
