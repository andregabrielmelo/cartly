namespace Cartly.Web.Endpoints.Authentication.ConfirmEmail;

public sealed class ConfirmEmailValidator : Validator<ConfirmEmailRequest>
{
    public ConfirmEmailValidator()
    {
        RuleFor(x => x.UserId)
            .GreaterThan(0)
            .WithMessage("The link is incomplete. Open it from the email again.");
        RuleFor(x => x.Code).NotEmpty().WithMessage("The code is required.");
    }
}
