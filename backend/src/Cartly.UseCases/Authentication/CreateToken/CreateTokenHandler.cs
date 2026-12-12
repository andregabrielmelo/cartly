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
        var account = await identity.CheckPasswordAsync(
            command.Email,
            command.Password,
            cancellationToken
        );
        // A wrong password, an unknown email or a locked-out account is AccountErrors.WrongCredentials,
        // and an unconfirmed email AccountErrors.EmailNotConfirmed.
        if (!account.TryGetValue(out var checkedAccount, out var error))
        {
            return error;
        }

        return await tokens.GetTokenAsync(checkedAccount.Id, cancellationToken);
    }
}
