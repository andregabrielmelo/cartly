using Cartly.Core.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Authentication.ForgotPassword;

/// <summary>
/// Emails a password reset link to a confirmed account. Succeeds whether or not the email
/// has an account, so the answer reveals nothing; a failed send is logged, not reported, for the
/// same reason.
/// </summary>
public class ForgotPasswordHandler(IIdentityService identity, ILogger<ForgotPasswordHandler> logger)
    : ICommandHandler<ForgotPasswordCommand, Result>
{
    public async ValueTask<Result> Handle(
        ForgotPasswordCommand command,
        CancellationToken cancellationToken
    )
    {
        var email = EmailAddress.Create(command.Email);
        if (!email.IsSuccess)
        {
            return email.Error;
        }

        try
        {
            await identity.SendPasswordResetAsync(email.GetValue(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Never the address: it's personal data.
            logger.LogWarning("Could not email a password reset link: {Error}", exception.Message);
        }
        return Result.Success;
    }
}
