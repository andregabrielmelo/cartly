using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Events;
using Cartly.UseCases.Authentication;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Caching.Hybrid;

namespace Cartly.UseCases.Users.Register;

/// <summary>
/// Creates the profile and its account (<see cref="IIdentityService"/>), adds the account to
/// <see cref="Role.Member"/>, emails the confirmation link, then announces the registration
/// (<see cref="UserRegisteredDomainEvent"/>, handled in Core). The email is sent here rather than
/// from a domain event handler because it needs <see cref="IIdentityService"/>, a UseCases port
/// that Core's handlers can't see; if sending fails, the request fails, and the user can ask for
/// another link (<c>POST /auth/resend-confirmation</c>). Joining the role is a second save: if it
/// fails, the account stays without a role (and so without permissions), and nothing is sent or
/// announced. Last, it drops the cached user list (<see cref="CacheTags.UserList"/>), which the new
/// user now belongs to.
/// </summary>
public class RegisterUserHandler(IIdentityService identity, IMediator mediator, HybridCache cache)
    : ICommandHandler<RegisterUserCommand, Result<UserId>>
{
    public async ValueTask<Result<UserId>> Handle(
        RegisterUserCommand command,
        CancellationToken cancellationToken
    )
    {
        var created = await identity.CreateUserAsync(
            command.Name,
            command.Email,
            command.Password,
            cancellationToken
        );
        if (!created.IsSuccess)
        {
            return created.ForField("password", AccountErrors.PasswordRejected);
        }

        var inRole = await identity.AddToRolesAsync(
            created.Value,
            [Role.Member],
            cancellationToken
        );
        if (!inRole.IsSuccess)
        {
            return inRole;
        }

        await identity.SendEmailConfirmationAsync(created.Value, cancellationToken);

        await mediator.Publish(
            new UserRegisteredDomainEvent(created.Value, command.Name, command.Email),
            cancellationToken
        );

        await cache.RemoveByTagAsync(CacheTags.UserList, cancellationToken);

        return created;
    }
}
