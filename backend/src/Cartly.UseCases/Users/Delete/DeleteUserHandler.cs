using Cartly.Core.Aggregates.UserAggregate;
using Cartly.Core.Aggregates.UserAggregate.Errors;
using Cartly.UseCases.Caching;
using Microsoft.Extensions.Caching.Hybrid;

namespace Cartly.UseCases.Users.Delete;

/// <summary>Deletes the user (and, by cascade, their account), then drops their cached reads (<see cref="CacheTags.User"/>) and the cached user list.</summary>
public class DeleteUserHandler(IRepository<User> repository, HybridCache cache)
    : ICommandHandler<DeleteUserCommand, Result>
{
    public async ValueTask<Result> Handle(
        DeleteUserCommand request,
        CancellationToken cancellationToken
    )
    {
        var user = await repository.GetByIdAsync(request.UserId, cancellationToken);
        if (user == null)
            return UserErrors.NotFound;

        await repository.DeleteAsync(user, cancellationToken);
        await cache.RemoveByTagAsync(
            [CacheTags.User(user.Id), CacheTags.UserList],
            cancellationToken
        );
        return Result.Success();
    }
}
