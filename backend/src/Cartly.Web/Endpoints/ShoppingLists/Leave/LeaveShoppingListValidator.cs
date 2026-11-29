namespace Cartly.Web.Endpoints.ShoppingLists.Leave;

public sealed class LeaveShoppingListValidator : Validator<LeaveShoppingListRequest>
{
    public LeaveShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
