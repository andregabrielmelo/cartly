namespace Cartly.Web.Endpoints.ShoppingLists.DeleteShoppingList;

public sealed class DeleteShoppingListValidator : Validator<DeleteShoppingListRequest>
{
    public DeleteShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
