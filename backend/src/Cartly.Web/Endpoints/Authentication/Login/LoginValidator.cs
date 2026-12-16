using Cartly.UseCases.Constants;
using Cartly.Web.Validation;

namespace Cartly.Web.Endpoints.Authentication.Login;

public sealed class LoginValidator : Validator<LoginRequest>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).ValidEmailAddress();
        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("The password is required.")
            .MinimumLength(PasswordConstants.MinLength)
            .WithMessage(
                $"The password must be at least {PasswordConstants.MinLength} characters long."
            )
            .MaximumLength(PasswordConstants.MaxLength)
            .WithMessage(
                $"The current password must be at most {PasswordConstants.MaxLength} characters long."
            );
    }
}
