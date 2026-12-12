namespace Cartly.UseCases.Authentication.ChangePassword;

/// <summary>
/// Changes the password. The account's security stamp changes with it, so Identity ends every
/// other session at its next stamp check; this one gets a new cookie.
/// </summary>
public class ChangePasswordHandler(IIdentityService identity)
    : ICommandHandler<ChangePasswordCommand, Result>
{
    public async ValueTask<Result> Handle(
        ChangePasswordCommand command,
        CancellationToken cancellationToken
    )
    {
        var changed = await identity.ChangePasswordAsync(
            command.UserId,
            command.CurrentPassword,
            command.NewPassword,
            cancellationToken
        );
        if (changed is Error error)
        {
            return error;
        }

        await identity.RefreshSignInAsync(command.UserId, cancellationToken);
        return Success.Instance;
    }
}
