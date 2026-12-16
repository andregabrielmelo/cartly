using Cartly.Core.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Authentication.ResendConfirmation;

/// <summary>
/// Sends another confirmation link. Succeeds whether or not the email has an account,
/// so the answer reveals nothing; a failed send is logged, not reported, for the same reason.
/// </summary>
public class ResendConfirmationHandler(
    IIdentityService identity,
    ILogger<ResendConfirmationHandler> logger
) : ICommandHandler<ResendConfirmationCommand, Result>
{
    public async ValueTask<Result> Handle(
        ResendConfirmationCommand command,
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
            await identity.SendEmailConfirmationAsync(email.GetValue(), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Never the address: it's personal data.
            logger.LogWarning("Could not email a confirmation link: {Error}", exception.Message);
        }
        return Result.Success;
    }
}
