using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Constants;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace Cartly.UseCases.Guests.Create;

/// <summary>
/// Makes a guest and a friend for them (both <see cref="Role.Guest"/> accounts, so the cleanup
/// deletes both), saves the sample lists they share (<see cref="GuestSampleLists"/>), and signs the
/// guest in. Refused with <see cref="GuestErrors.TooManyGuests"/> once
/// <see cref="GuestConstants.MaxAccounts"/> guest accounts exist. The steps save separately: if a
/// later one fails, what the earlier ones made is still a guest account, which the cleanup deletes
/// on schedule (ADR 048).
/// </summary>
public class CreateGuestHandler(
    IIdentityService identity,
    IRepository<ShoppingList> shoppingLists,
    HybridCache cache,
    TimeProvider time,
    ILogger<CreateGuestHandler> logger
) : ICommandHandler<CreateGuestCommand, Result<UserId>>
{
    public static readonly UserName GuestName = UserName.From("Guest");

    public static readonly UserName FriendName = UserName.From("Maria Souza");

    public async ValueTask<Result<UserId>> Handle(
        CreateGuestCommand command,
        CancellationToken cancellationToken
    )
    {
        var guests = await identity.ListUserIdsInRoleAsync(Role.Guest, cancellationToken);
        if (guests.Count + 2 > GuestConstants.MaxAccounts)
        {
            logger.LogWarning(
                "Refused a guest: {GuestCount} guest accounts exist, at most {MaxAccounts}",
                guests.Count,
                GuestConstants.MaxAccounts
            );
            return GuestErrors.TooManyGuests;
        }

        var guest = await identity.CreateGuestAsync(GuestName, cancellationToken);
        if (!guest.IsSuccess)
        {
            return guest.Error;
        }
        var friend = await identity.CreateGuestAsync(FriendName, cancellationToken);
        if (!friend.IsSuccess)
        {
            return friend.Error;
        }

        var guestId = guest.GetValue();
        await shoppingLists.AddRangeAsync(
            GuestSampleLists.For(guestId, friend.GetValue(), time.GetUtcNow()),
            cancellationToken
        );

        await identity.SignInAsync(guestId, cancellationToken);
        await cache.RemoveByTagAsync(CacheTags.UserList, cancellationToken);
        return guestId;
    }
}
