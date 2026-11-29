namespace Cartly.Web.Endpoints.ShoppingLists.GetById;

public sealed class GetShoppingListValidator : Validator<GetShoppingListRequest>
{
    public GetShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
