using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Constants;
using Cartly.UseCases.Guests;
using Cartly.UseCases.Guests.Create;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cartly.UnitTests.UseCases.Guests;

public class CreateGuestHandlerHandle
{
    private static readonly UserId Guest = UserId.From(7);
    private static readonly UserId Friend = UserId.From(8);

    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly IRepository<ShoppingList> _lists = Substitute.For<IRepository<ShoppingList>>();
    private readonly HybridCache _cache = Substitute.For<HybridCache>();

    public CreateGuestHandlerHandle()
    {
        GuestsExist(0);
        _identity
            .CreateGuestAsync(CreateGuestHandler.GuestName, Arg.Any<CancellationToken>())
            .Returns(Guest);
        _identity
            .CreateGuestAsync(CreateGuestHandler.FriendName, Arg.Any<CancellationToken>())
            .Returns(Friend);
    }

    private void GuestsExist(int count) =>
        _identity
            .ListUserIdsInRoleAsync(Role.Guest, Arg.Any<CancellationToken>())
            .Returns([.. Enumerable.Range(1, Math.Max(count, 0)).Select(UserId.From)]);

    private Task<Result<UserId>> Create() =>
        new CreateGuestHandler(
            _identity,
            _lists,
            _cache,
            TimeProvider.System,
            NullLogger<CreateGuestHandler>.Instance
        )
            .Handle(new CreateGuestCommand(), TestContext.Current.CancellationToken)
            .AsTask();

    [Fact]
    public async Task SignsInTheNewGuest()
    {
        (await Create()).ShouldSucceed().ShouldBe(Guest);

        await _identity.Received(1).SignInAsync(Guest, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SavesTheSampleListsSharedBetweenTheGuestAndTheirFriend()
    {
        await Create();

        await _lists
            .Received(1)
            .AddRangeAsync(
                Arg.Is<IEnumerable<ShoppingList>>(lists =>
                    lists.Count() == 2
                    && lists.All(list => list.RoleOf(Guest) != null && list.RoleOf(Friend) != null)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task DropsTheCachedUserList()
    {
        await Create();

        await _cache.Received(1).RemoveByTagAsync(CacheTags.UserList, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RefusesOnceTwoMoreAccountsWouldPassTheMaximum()
    {
        GuestsExist(GuestConstants.MaxAccounts - 1);

        (await Create()).ShouldFailWith(GuestErrors.TooManyGuests);

        await _identity
            .DidNotReceiveWithAnyArgs()
            .CreateGuestAsync(CreateGuestHandler.GuestName, CancellationToken.None);
        await _identity.DidNotReceiveWithAnyArgs().SignInAsync(Guest, CancellationToken.None);
    }

    [Fact]
    public async Task PassesOnARefusedAccountWithoutSigningIn()
    {
        var refused = Result.Unexpected("Identity refused the account.");
        _identity
            .CreateGuestAsync(CreateGuestHandler.GuestName, Arg.Any<CancellationToken>())
            .Returns(refused);

        (await Create()).ShouldFailWith(refused);

        await _identity.DidNotReceiveWithAnyArgs().SignInAsync(Guest, CancellationToken.None);
    }
}
