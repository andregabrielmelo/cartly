namespace Cartly.UseCases.Authentication.Login;

/// <summary>
/// Checks the credentials with Identity (lockout included), then signs the account in, which sets
/// Identity's session cookie. An unknown email, a wrong password and a locked-out account get the
/// same answer, so the response doesn't reveal who has an account; only someone who knows the
/// password learns that it still needs confirming.
/// </summary>
public class LoginHandler(IIdentityService identity) : ICommandHandler<LoginCommand, Result>
{
    public async ValueTask<Result> Handle(LoginCommand command, CancellationToken cancellationToken)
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

        await identity.SignInAsync(checkedAccount.Id, cancellationToken);
        return Success.Instance;
    }
}
