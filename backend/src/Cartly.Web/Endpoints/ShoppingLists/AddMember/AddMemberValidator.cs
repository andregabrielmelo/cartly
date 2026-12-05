namespace Cartly.Web.Endpoints.ShoppingLists.AddMember;

public sealed class AddMemberValidator : Validator<AddMemberRequest>
{
    public AddMemberValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InvitationToken).NotEmpty().MaximumLength(100);
    }
}
