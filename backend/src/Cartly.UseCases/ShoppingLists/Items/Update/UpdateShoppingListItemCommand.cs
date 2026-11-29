using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Edits an item like a PATCH: fields left null keep their value, and the <c>Clear*</c> flags
/// remove the note, the quantity or the price. A completed list takes only quantity and price
/// corrections.
/// </summary>
public record UpdateShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId ItemId,
    ShoppingListItemName? Name,
    ShoppingListItemCategory? Category,
    ShoppingListItemNote? Note,
    bool ClearNote,
    decimal? Quantity,
    MeasurementUnit? Unit,
    bool ClearQuantity,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    bool ClearPrice
) : ICommand<Result<ShoppingListDto>>;
