namespace Cartly.Web.Endpoints.ShoppingLists.Delete;

public sealed class DeleteShoppingListValidator : Validator<DeleteShoppingListRequest>
{
    public DeleteShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
