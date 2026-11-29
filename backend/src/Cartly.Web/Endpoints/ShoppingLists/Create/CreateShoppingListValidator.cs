using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.Web.Endpoints.ShoppingLists.Create;

public sealed class CreateShoppingListValidator : Validator<CreateShoppingListRequest>
{
    public CreateShoppingListValidator()
    {
        RuleFor(x => x.Name).NotEmpty().Text(ShoppingListName.MaxLength);
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
    }
}
