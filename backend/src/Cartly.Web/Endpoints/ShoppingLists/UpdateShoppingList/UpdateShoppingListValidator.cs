using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.Web.Endpoints.ShoppingLists.UpdateShoppingList;

public sealed class UpdateShoppingListValidator : Validator<UpdateShoppingListRequest>
{
    public UpdateShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name)
            .Must(text => text is null || !string.IsNullOrWhiteSpace(text))
            .WithMessage("Must not be blank.")
            .MaximumLength(ShoppingListName.MaxLength);
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
    }
}
