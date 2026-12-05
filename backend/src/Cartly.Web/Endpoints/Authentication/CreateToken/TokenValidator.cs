using Cartly.UseCases.Constants;

namespace Cartly.Web.Endpoints.Authentication.CreateToken;

public sealed class TokenValidator : Validator<TokenRequest>
{
    public TokenValidator()
    {
        RuleFor(x => x.Email).EmailAddress().WithMessage("The email address is invalid.");
        RuleFor(x => x.Password)
            .NotEmpty()
            .WithMessage("The password is required.")
            .MaximumLength(PasswordConstants.MaxLength)
            .WithMessage(
                $"The password must be at most {PasswordConstants.MaxLength} characters long."
            );
    }
}
