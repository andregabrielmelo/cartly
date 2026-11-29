namespace Cartly.Web.Endpoints.Invitations.List;

public sealed class ListInvitationsValidator : Validator<ListInvitationsRequest>
{
    public ListInvitationsValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
    }
}
