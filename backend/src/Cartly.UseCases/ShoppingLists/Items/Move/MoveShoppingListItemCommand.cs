using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Items.Move;

/// <summary>Moves an item to just after <paramref name="AfterItemId"/>, or to the top when it's null.</summary>
public record MoveShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId ItemId,
    ShoppingListItemId? AfterItemId
) : ICommand<Result<ShoppingListDto>>;
