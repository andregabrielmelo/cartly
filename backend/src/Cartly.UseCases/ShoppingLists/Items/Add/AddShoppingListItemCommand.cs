using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.UseCases.ShoppingLists.Items.Add;

/// <summary>
/// Adds an item at the end of an active list. <paramref name="ItemId"/> may come from the client;
/// adding the same id again changes nothing, so a retried request is harmless.
/// </summary>
public record AddShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId? ItemId,
    ShoppingListItemName Name,
    ShoppingListItemCategory? Category,
    ShoppingListItemNote? Note,
    decimal? Quantity,
    MeasurementUnit? Unit,
    decimal? PriceAmount,
    PriceBasis? PriceBasis
) : ICommand<Result<ShoppingListDto>>;
