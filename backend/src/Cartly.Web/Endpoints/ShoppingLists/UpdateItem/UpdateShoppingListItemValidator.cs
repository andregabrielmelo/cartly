using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;

namespace Cartly.Web.Endpoints.ShoppingLists.UpdateItem;

public sealed class UpdateShoppingListItemValidator : Validator<UpdateShoppingListItemRequest>
{
    public UpdateShoppingListItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.ItemId).NotEmpty();
        RuleFor(x => x.Name).Text(ShoppingListItemName.MaxLength);
        RuleFor(x => x.Note).MaximumLength(ShoppingListItemNote.MaxLength);
        // Without a unit, the item keeps its own, which only the use case knows.
        RuleFor(x => x.Quantity)
            .QuantityValue()
            .Must((request, quantity) => ShoppingListRules.FitsUnit(quantity, request.Unit, null))
            .WithMessage("Must be a whole number for pieces and packs.");
        RuleFor(x => x.Unit).OneOf<UpdateShoppingListItemRequest, MeasurementUnit>();
        RuleFor(x => x.PriceAmount).Amount();
        RuleFor(x => x.PriceBasis).OneOfEnum<UpdateShoppingListItemRequest, PriceBasis>();
    }
}
