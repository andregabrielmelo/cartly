using Cartly.UseCases.Constants;

namespace Cartly.Web.Endpoints.Authentication.ChangePassword;

public sealed class ChangePasswordValidator : Validator<ChangePasswordRequest>
{
    public ChangePasswordValidator()
    {
        RuleFor(x => x.CurrentPassword)
            .NotEmpty()
            .WithMessage("The current password is required.")
            .MinimumLength(PasswordConstants.MinLength)
            .WithMessage(
                $"The current password must be at least {PasswordConstants.MinLength} characters long."
            )
            .MaximumLength(PasswordConstants.MaxLength)
            .WithMessage(
                $"The current password must be at most {PasswordConstants.MaxLength} characters long."
            );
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
        ;
    }
}
