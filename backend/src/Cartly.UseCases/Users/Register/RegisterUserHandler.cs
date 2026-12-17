using Cartly.Core.Aggregates.UserAggregate.Events;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Users.Register;

/// <summary>
/// Creates the profile and its account (<see cref="IIdentityService"/>), adds the account to
/// <see cref="Role.Member"/>, emails the confirmation link, then announces the registration
/// (<see cref="UserRegisteredDomainEvent"/>, handled in Core). The email is sent here rather than
/// from a domain event handler because it needs <see cref="IIdentityService"/>, a UseCases port
/// that Core's handlers can't see. A failed send is logged and the registration still succeeds:
/// the account is saved by then, and the user can ask for another link
/// (<c>POST /auth/resend-confirmation</c>). Joining the role is a second save: if it
/// fails, the account stays without a role (and so without permissions), and nothing is sent or
/// announced. Last, it drops the cached user list (<see cref="CacheTags.UserList"/>), which the new
/// user now belongs to.
/// </summary>
public class RegisterUserHandler(
    IIdentityService identity,
    IMediator mediator,
    HybridCache cache,
    ILogger<RegisterUserHandler> logger
) : ICommandHandler<RegisterUserCommand, Result<UserId>>
{
    public async ValueTask<Result<UserId>> Handle(
        RegisterUserCommand command,
        CancellationToken cancellationToken
    )
    {
        if (!EmailAddress.TryCreate(command.Email, out var email))
        {
            return AccountErrors.InvalidEmail;
        }

        var created = await identity.CreateUserAsync(
            command.Name,
            email,
            command.Password,
            cancellationToken
        );
        if (!created.IsSuccess)
        {
            return created.Error;
        }

        var userId = created.GetValue();
        var inRole = await identity.AddToRolesAsync(userId, [Role.Member], cancellationToken);
        if (!inRole.IsSuccess)
        {
            return inRole.Error;
        }

        try
        {
            await identity.SendEmailConfirmationAsync(userId, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(
                "Could not email the confirmation link to user {UserId}: {Error}",
                userId.Value,
                exception.Message
            );
        }

        await mediator.Publish(
            new UserRegisteredDomainEvent(userId, command.Name, email),
            cancellationToken
        );

        await cache.RemoveByTagAsync(CacheTags.UserList, cancellationToken);

        return userId;
    }
}
