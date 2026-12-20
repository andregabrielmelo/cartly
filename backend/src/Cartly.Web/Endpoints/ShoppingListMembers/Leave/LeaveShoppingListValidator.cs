namespace Cartly.Web.Endpoints.ShoppingListMembers.Leave;

public sealed class LeaveShoppingListValidator : Validator<LeaveShoppingListRequest>
{
    public LeaveShoppingListValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
