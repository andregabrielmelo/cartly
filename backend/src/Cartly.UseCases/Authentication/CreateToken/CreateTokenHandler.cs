using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication.CreateToken;

/// <summary>
/// Checks the credentials exactly as signing in does (<c>LoginHandler</c>: lockout included, one
/// answer for an unknown email, a wrong password and a locked-out account, <c>Forbidden</c> for an
/// unconfirmed email), then issues a token instead of setting the cookie.
/// </summary>
public class CreateTokenHandler(IIdentityService identity, ITokenClaimsService tokens)
    : ICommandHandler<CreateTokenCommand, Result<AccessToken>>
{
    public async ValueTask<Result<AccessToken>> Handle(
        CreateTokenCommand command,
        CancellationToken cancellationToken
    )
    {
        var email = EmailAddress.Create(command.Email);
        if (!email.IsSuccess)
        {
            return email.Error;
        }

        var account = await identity.CheckPasswordAsync(
            email.GetValue(),
            command.Password,
            cancellationToken
        );
        // A wrong password, an unknown email or a locked-out account is AccountErrors.WrongCredentials,
        // and an unconfirmed email AccountErrors.EmailNotConfirmed.
        if (!account.IsSuccess)
        {
            return account.Error;
        }

        return await tokens.GetTokenAsync(account.GetValue().Id, cancellationToken);
    }
}
