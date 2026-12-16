using Cartly.Web.Validation;

namespace Cartly.Web.Endpoints.Authentication.ResendConfirmation;

public sealed class ResendConfirmationValidator : Validator<ResendConfirmationRequest>
{
    public ResendConfirmationValidator()
    {
        RuleFor(x => x.Email).ValidEmailAddress();
    }
}
