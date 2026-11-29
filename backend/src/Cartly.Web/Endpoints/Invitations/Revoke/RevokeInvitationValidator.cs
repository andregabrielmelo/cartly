namespace Cartly.Web.Endpoints.Invitations.Revoke;

public sealed class RevokeInvitationValidator : Validator<RevokeInvitationRequest>
{
    public RevokeInvitationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.InvitationId).NotEmpty();
    }
}
