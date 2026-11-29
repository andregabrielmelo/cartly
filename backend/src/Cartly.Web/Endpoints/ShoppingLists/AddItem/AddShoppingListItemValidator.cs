using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.Web.Endpoints.ShoppingLists.AddItem;

public sealed class AddShoppingListItemValidator : Validator<AddShoppingListItemRequest>
{
    public AddShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEqual(Guid.Empty);
        RuleFor(x => x.Name).NotEmpty().Text(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
        RuleFor(x => x.Quantity)
            .QuantityValue()
            .Must(
                (request, quantity) =>
                    ShoppingListRules.FitsUnit(quantity, request.Unit, MeasurementUnit.Piece)
            )
            .WithMessage("Must be a whole number for pieces and packs.");
        RuleFor(x => x.Unit).OneOf<AddShoppingListItemRequest, MeasurementUnit>();
        RuleFor(x => x.PriceAmount).Amount();
        RuleFor(x => x.PriceBasis).OneOfEnum<AddShoppingListItemRequest, PriceBasis>();
    }
}
