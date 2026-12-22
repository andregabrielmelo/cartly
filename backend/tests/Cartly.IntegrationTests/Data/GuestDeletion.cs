using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Infrastructure.Identity;
using Cartly.UseCases.Guests.Create;
using Cartly.UseCases.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// What deleting a guest's profile takes with it, which the cleanup relies on (ADR 048): the
/// database's cascades, not code, remove the rest.
/// </summary>
public class GuestDeletion(PostgresDatabaseFixture database) : BaseEfRepoTestFixture(database)
{
    private async Task<(UserId Guest, UserId Friend, IReadOnlyList<ShoppingList> Lists)> SeedAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var identity = Services.GetRequiredService<IIdentityService>();
        var guest = (
            await identity.CreateGuestAsync(UserName.From("Guest"), cancellationToken)
        ).ShouldSucceed();
        var friend = (
            await identity.CreateGuestAsync(UserName.From("Maria Souza"), cancellationToken)
        ).ShouldSucceed();
        var lists = GuestSampleLists.For(guest, friend, DateTimeOffset.UtcNow);
        await GetRepository<ShoppingList>().AddRangeAsync(lists, cancellationToken);
        return (guest, friend, lists);
    }

    [Fact]
    public async Task DeletesTheAccountAndTheListsTheGuestOwns()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (guest, _, lists) = await SeedAsync();
        var users = GetRepository<User>();

        await users.DeleteAsync(
            (await users.GetByIdAsync(guest, cancellationToken))!,
            cancellationToken
        );

        using var scope = NewScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDatabaseContext>();
        (
            await db.ShoppingLists.AnyAsync(list => list.Id == lists[0].Id, cancellationToken)
        ).ShouldBeFalse();
        (
            await scope
                .ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .Users.AnyAsync(account => account.ProfileId == guest, cancellationToken)
        ).ShouldBeFalse();
    }

    [Fact]
    public async Task TakesTheGuestOffTheListsSharedWithThem()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var (guest, _, lists) = await SeedAsync();
        var users = GetRepository<User>();

        await users.DeleteAsync(
            (await users.GetByIdAsync(guest, cancellationToken))!,
            cancellationToken
        );

        using var scope = NewScope();
        var shared = await scope
            .ServiceProvider.GetRequiredService<ApplicationDatabaseContext>()
            .ShoppingLists.Include(list => list.Members)
            .SingleAsync(list => list.Id == lists[1].Id, cancellationToken);
        shared.RoleOf(guest).ShouldBeNull();
    }
}
