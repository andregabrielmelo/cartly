namespace Cartly.Web.Endpoints.ShoppingLists.RemoveMember;

public sealed class RemoveMemberValidator : Validator<RemoveMemberRequest>
{
    public RemoveMemberValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.UserId).GreaterThan(0);
    }
}
