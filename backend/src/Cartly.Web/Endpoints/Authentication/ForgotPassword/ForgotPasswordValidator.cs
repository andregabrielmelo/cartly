using Cartly.Web.Validation;

namespace Cartly.Web.Endpoints.Authentication.ForgotPassword;

public sealed class ForgotPasswordValidator : Validator<ForgotPasswordRequest>
{
    public ForgotPasswordValidator()
    {
        RuleFor(x => x.Email).ValidEmailAddress();
    }
}
