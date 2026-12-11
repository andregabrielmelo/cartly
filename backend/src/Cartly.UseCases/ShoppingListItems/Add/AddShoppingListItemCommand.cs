using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListItems.Add;

/// <summary>
/// Adds an item at the end of the list. <paramref name="ItemId"/> may come from the client;
/// adding the same id again changes nothing, so a retried request is harmless.
/// </summary>
public record AddShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId? ItemId,
    ShoppingListItemName Name,
    ShoppingListItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? UnitPrice
) : ICommand<Result<ShoppingListDto>>;
