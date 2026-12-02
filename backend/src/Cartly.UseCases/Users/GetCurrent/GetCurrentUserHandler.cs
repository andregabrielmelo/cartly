using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Errors;
using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.Core.ValueObjects;
using Cartly.UseCases.Interfaces;

namespace Cartly.UseCases.Users.GetCurrent;

public record CurrentUserDto(UserId Id, UserName Name, EmailAddress Email);

/// <summary>
/// The caller's own profile, with their account's email. <c>NotFound</c> when the user was
/// deleted while their session cookie is still valid (until its next security stamp check).
/// </summary>
public class GetCurrentUserHandler(IRepository<User> repository, IIdentityService identity)
    : IQueryHandler<GetCurrentUserQuery, Result<CurrentUserDto>>
{
    public async ValueTask<Result<CurrentUserDto>> Handle(
        GetCurrentUserQuery query,
        CancellationToken cancellationToken
    )
    {
        var user = await repository.FirstOrDefaultAsync(
            new UserByIdSpecification(query.UserId),
            cancellationToken
        );
        if (user is null)
            return UserErrors.NotFound;

        var account = await identity.GetUserAsync(user.Id, cancellationToken);
        if (account is null)
            return UserErrors.NotFound;

        return new CurrentUserDto(user.Id, user.Name, account.Email);
    }
}
