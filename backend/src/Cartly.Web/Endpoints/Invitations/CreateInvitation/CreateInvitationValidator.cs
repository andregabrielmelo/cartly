namespace Cartly.Web.Endpoints.Invitations.CreateInvitation;

public sealed class CreateInvitationValidator : Validator<CreateInvitationRequest>
{
    public CreateInvitationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Email)
            .EmailAddress()
            .MaximumLength(320)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 30);
        RuleFor(x => x.MaxUses).InclusiveBetween(1, 20);
    }
}
