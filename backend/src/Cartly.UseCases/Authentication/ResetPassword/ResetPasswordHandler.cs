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
        var email = EmailAddress.Create(command.Email);
        if (!email.IsSuccess)
        {
            return email.Error;
        }

        return await identity.ResetPasswordAsync(
            email.GetValue(),
            command.Code,
            command.NewPassword,
            cancellationToken
        );
    }
}
