namespace Cartly.Web.Endpoints.ShoppingLists.Get;

public sealed class GetShoppingListValidator : Validator<GetShoppingListRequest>
{
    public GetShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
