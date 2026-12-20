using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Constants;
using Microsoft.Extensions.Caching.Hybrid;

namespace Cartly.UseCases.Guests.DeleteExpired;

/// <summary>
/// Deletes every <see cref="Role.Guest"/> profile created more than
/// <see cref="GuestConstants.Lifetime"/> ago. The database cascades the rest: the account, the
/// lists the guest owns (with their items, members and invitation links), the guest's places on
/// other lists and the invitations they made. At most <see cref="GuestConstants.MaxAccounts"/>
/// at a time, since no more guests can exist.
/// </summary>
public class DeleteExpiredGuestsHandler(
    IIdentityService identity,
    IRepository<User> users,
    HybridCache cache,
    TimeProvider time
) : ICommandHandler<DeleteExpiredGuestsCommand, Result<int>>
{
    public async ValueTask<Result<int>> Handle(
        DeleteExpiredGuestsCommand command,
        CancellationToken cancellationToken
    )
    {
        var guests = await identity.ListUserIdsInRoleAsync(Role.Guest, cancellationToken);
        if (guests.Count == 0)
        {
            return 0;
        }

        var expired = await users.ListAsync(
            new UsersCreatedBeforeSpecification(guests, time.GetUtcNow() - GuestConstants.Lifetime),
            cancellationToken
        );
        if (expired.Count == 0)
        {
            return 0;
        }

        await users.DeleteRangeAsync(expired, cancellationToken);
        await cache.RemoveByTagAsync(
            [.. expired.Select(user => CacheTags.User(user.Id)), CacheTags.UserList],
            cancellationToken
        );
        return expired.Count;
    }
}
