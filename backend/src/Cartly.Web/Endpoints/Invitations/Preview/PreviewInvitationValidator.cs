namespace Cartly.Web.Endpoints.Invitations.Preview;

public sealed class PreviewInvitationValidator : Validator<PreviewInvitationRequest>
{
    public PreviewInvitationValidator()
    {
        RuleFor(x => x.Token).NotEmpty().MaximumLength(100);
    }
}
