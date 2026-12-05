namespace Cartly.Web.Endpoints.ShoppingLists.GetShoppingList;

public sealed class GetShoppingListValidator : Validator<GetShoppingListRequest>
{
    public GetShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
