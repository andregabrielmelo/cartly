using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Edits an item like a PATCH: fields left null keep their value, and the <c>Clear*</c> flags
/// remove the note, the quantity or the price. A completed list takes only quantity and price
/// corrections.
/// </summary>
public record UpdateShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId ItemId,
    ItemName? Name,
    ItemCategory? Category,
    ItemNote? Note,
    bool ClearNote,
    decimal? Quantity,
    MeasurementUnit? Unit,
    bool ClearQuantity,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    bool ClearPrice
) : ICommand<Result<ShoppingListDto>>;
