using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases.ShoppingLists;

namespace Cartly.UseCases.ShoppingListItems.Update;

/// <summary>
/// Edits an item like a PATCH: fields left null keep their value, and the <c>Clear*</c> flags
/// remove the note, the quantity or the unit price. <paramref name="Checked"/> puts the item in the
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
    decimal? UnitPrice,
    bool ClearUnitPrice,
    bool? Checked
) : ICommand<Result<ShoppingListDto>>;
