using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.UseCases.ShoppingLists.Items.Check;

/// <summary>
/// Checks or unchecks an item: absolute, never a toggle, so repeating it changes nothing. On a
/// completed list it corrects whether the item was bought.
/// </summary>
public record SetShoppingListItemCheckedCommand(
    ShoppingListId ListId,
    ShoppingListItemId ItemId,
    bool IsChecked
) : ICommand<Result<ShoppingListDto>>;
