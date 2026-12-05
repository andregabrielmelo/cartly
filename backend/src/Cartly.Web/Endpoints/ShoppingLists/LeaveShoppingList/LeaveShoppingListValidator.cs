namespace Cartly.Web.Endpoints.ShoppingLists.LeaveShoppingList;

public sealed class LeaveShoppingListValidator : Validator<LeaveShoppingListRequest>
{
    public LeaveShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
