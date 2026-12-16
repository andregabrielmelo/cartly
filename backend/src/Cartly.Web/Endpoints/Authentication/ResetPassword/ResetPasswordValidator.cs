using Cartly.UseCases.Constants;
using Cartly.Web.Validation;

namespace Cartly.Web.Endpoints.Authentication.ResetPassword;

public sealed class ResetPasswordValidator : Validator<ResetPasswordRequest>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.Email).ValidEmailAddress();

        RuleFor(x => x.Code).NotEmpty().WithMessage("The code is required.");

        RuleFor(x => x.NewPassword)
            .NotEmpty()
            .WithMessage("The new password is required.")
            .MinimumLength(PasswordConstants.MinLength)
            .WithMessage(
                $"The new password must be at least {PasswordConstants.MinLength} characters long."
            )
            .MaximumLength(PasswordConstants.MaxLength)
            .WithMessage(
                $"The new password must be at most {PasswordConstants.MaxLength} characters long."
            );
    }
}
