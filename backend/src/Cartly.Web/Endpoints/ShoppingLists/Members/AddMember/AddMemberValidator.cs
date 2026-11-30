namespace Cartly.Web.Endpoints.ShoppingLists.Members.AddMember;

public sealed class AddMemberValidator : Validator<AddMemberRequest>
{
    public AddMemberValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InvitationToken).NotEmpty().MaximumLength(100);
    }
}
