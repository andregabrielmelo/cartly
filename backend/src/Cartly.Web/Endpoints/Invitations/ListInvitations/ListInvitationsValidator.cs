namespace Cartly.Web.Endpoints.Invitations.ListInvitations;

public sealed class ListInvitationsValidator : Validator<ListInvitationsRequest>
{
    public ListInvitationsValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
