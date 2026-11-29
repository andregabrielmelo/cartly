using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.UseCases.ShoppingLists.Items.Update;

/// <summary>
/// Edits an item like a PATCH: fields left null keep their value, and the <c>Clear*</c> flags
/// remove the note, the quantity or the price. <paramref name="Checked"/> puts the item in the
/// cart or takes it out (absolute, never a toggle).
/// </summary>
public record UpdateShoppingListItemCommand(
    ShoppingListId ListId,
    ShoppingListItemId ItemId,
    ShoppingListItemName? Name,
    ShoppingListItemNote? Note,
    bool ClearNote,
    decimal? Quantity,
    MeasurementUnit? Unit,
    bool ClearQuantity,
    decimal? PriceAmount,
    PriceBasis? PriceBasis,
    bool ClearPrice,
    bool? Checked
) : ICommand<Result<ShoppingListDto>>;
