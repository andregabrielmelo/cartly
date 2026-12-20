using Cartly.Core.Aggregates.UserAggregate.Specifications;
using Cartly.UseCases.Authorization;
using Cartly.UseCases.Caching;
using Cartly.UseCases.Guests.DeleteExpired;
using Cartly.UseCases.Interfaces;
using Microsoft.Extensions.Caching.Hybrid;

namespace Cartly.UnitTests.UseCases.Guests;

public class DeleteExpiredGuestsHandlerHandle
{
    private readonly IIdentityService _identity = Substitute.For<IIdentityService>();
    private readonly IRepository<User> _users = Substitute.For<IRepository<User>>();
    private readonly HybridCache _cache = Substitute.For<HybridCache>();

    private Task<Result<int>> Delete() =>
        new DeleteExpiredGuestsHandler(_identity, _users, _cache, TimeProvider.System)
            .Handle(new DeleteExpiredGuestsCommand(), TestContext.Current.CancellationToken)
            .AsTask();

    private void GuestsAre(params int[] ids) =>
        _identity
            .ListUserIdsInRoleAsync(Role.Guest, Arg.Any<CancellationToken>())
            .Returns([.. ids.Select(UserId.From)]);

    private void ExpiredAre(params User[] users) =>
        _users
            .ListAsync(Arg.Any<UsersCreatedBeforeSpecification>(), Arg.Any<CancellationToken>())
            .Returns([.. users]);

    [Fact]
    public async Task DeletesTheExpiredGuestsAndDropsTheirCachedReads()
    {
        GuestsAre(1, 2);
        var expired = TestUsers.Saved(1);
        ExpiredAre(expired);

        (await Delete()).ShouldSucceed().ShouldBe(1);

        await _users
            .Received(1)
            .DeleteRangeAsync(
                Arg.Is<IEnumerable<User>>(users => users.Single() == expired),
                Arg.Any<CancellationToken>()
            );
        await _cache
            .Received(1)
            .RemoveByTagAsync(
                Arg.Is<IEnumerable<string>>(tags =>
                    tags.SequenceEqual(new[] { CacheTags.User(expired.Id), CacheTags.UserList })
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task DoesNothingWithoutGuests()
    {
        GuestsAre();

        (await Delete()).ShouldSucceed().ShouldBe(0);

        await _users
            .DidNotReceiveWithAnyArgs()
            .ListAsync(Arg.Any<UsersCreatedBeforeSpecification>(), CancellationToken.None);
    }

    [Fact]
    public async Task DoesNothingWhenNoGuestHasExpired()
    {
        GuestsAre(1);
        ExpiredAre();

        (await Delete()).ShouldSucceed().ShouldBe(0);

        await _users
            .DidNotReceiveWithAnyArgs()
            .DeleteRangeAsync(Arg.Any<IEnumerable<User>>(), CancellationToken.None);
    }
}
