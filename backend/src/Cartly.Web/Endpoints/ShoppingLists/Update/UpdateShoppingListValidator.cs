using Cartly.Core.Aggregates.ShoppingListAggregate;

namespace Cartly.Web.Endpoints.ShoppingLists.Update;

public sealed class UpdateShoppingListValidator : Validator<UpdateShoppingListRequest>
{
    public UpdateShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Name).Text(ShoppingListName.MaxLength);
        RuleFor(x => x.Store).MaximumLength(StoreName.MaxLength);
    }
}
