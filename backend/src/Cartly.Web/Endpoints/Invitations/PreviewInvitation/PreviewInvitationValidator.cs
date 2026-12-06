namespace Cartly.Web.Endpoints.Invitations.PreviewInvitation;

public sealed class PreviewInvitationValidator : Validator<PreviewInvitationRequest>
{
    public PreviewInvitationValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
    }
}
