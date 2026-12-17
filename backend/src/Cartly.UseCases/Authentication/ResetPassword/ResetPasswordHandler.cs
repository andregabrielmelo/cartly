using Cartly.Core.ValueObjects;

namespace Cartly.UseCases.Authentication.ResetPassword;

/// <summary>Sets a new password from a reset link; every existing session ends at its next refresh.</summary>
public class ResetPasswordHandler(IIdentityService identity)
    : ICommandHandler<ResetPasswordCommand, Result>
{
    public async ValueTask<Result> Handle(
        ResetPasswordCommand command,
        CancellationToken cancellationToken
    )
    {
        if (!EmailAddress.TryCreate(command.Email, out var email))
        {
            return AccountErrors.InvalidEmail;
        }

        return await identity.ResetPasswordAsync(
            email,
            command.Code,
            command.NewPassword,
            cancellationToken
        );
    }
}
