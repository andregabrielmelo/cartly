using System.Security.Cryptography;
using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <c>OptimisticLockInterceptor</c> (ADR 024) against Postgres: a save that changes anything in an
/// <see cref="IHasOptimisticLock"/> aggregate stores its version plus one on the root's row, even
/// when only an item or member changed or the clock hasn't moved; a save that changes nothing
/// leaves it; and a save from a stale copy is a <see cref="DbUpdateConcurrencyException"/>.
/// </summary>
public class OptimisticLockInterceptorSavingChanges(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StoresVersionOneForANewList()
    {
        var list = await SavedListAsync();

        (await ReloadAsync(list.Id)).Version.ShouldBe(1);
    }

    [Fact]
    public async Task StoresAHigherVersionWhenOnlyAnItemIsAddedCheckedOrRemoved()
    {
        var list = await SavedListAsync();
        var itemId = ShoppingListItemId.New();

        await ChangeAsync(list.Id, loaded => AddMilk(loaded, itemId));
        (await ReloadAsync(list.Id)).Version.ShouldBe(2);

        await ChangeAsync(list.Id, loaded =>
            loaded.SetItemChecked(itemId, true, loaded.OwnerId, DateTimeOffset.UtcNow)
        );
        (await ReloadAsync(list.Id)).Version.ShouldBe(3);

        await ChangeAsync(list.Id, loaded =>
        {
            loaded.RemoveItem(itemId);
        });
        (await ReloadAsync(list.Id)).Version.ShouldBe(4);
    }

    [Fact]
    public async Task StoresAHigherVersionWhenTheListItselfChanges()
    {
        var list = await SavedListAsync();

        await ChangeAsync(list.Id, loaded =>
        {
            loaded.Rename(ShoppingListName.From("Party"));
        });

        (await ReloadAsync(list.Id)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task StoresAHigherVersionWhenSomeoneJoins()
    {
        var list = await SavedListAsync();
        var member = NewUser();
        await GetRepository<User>().AddAsync(member, CancellationToken);

        await ChangeAsync(list.Id, loaded => loaded.AddMember(member.Id, DateTimeOffset.UtcNow));

        (await ReloadAsync(list.Id)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task RaisesTheVersionOncePerSaveHoweverManyChanges()
    {
        var list = await SavedListAsync();

        await ChangeAsync(list.Id, loaded =>
        {
            loaded.Rename(ShoppingListName.From("Party"));
            AddMilk(loaded, ShoppingListItemId.New());
            AddMilk(loaded, ShoppingListItemId.New());
        });

        (await ReloadAsync(list.Id)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task LeavesTheVersionWhenASaveChangesNothing()
    {
        var list = await SavedListAsync();
        var itemId = ShoppingListItemId.New();
        await ChangeAsync(list.Id, loaded => AddMilk(loaded, itemId));
        await ChangeAsync(list.Id, loaded =>
            loaded.SetItemChecked(itemId, true, loaded.OwnerId, DateTimeOffset.UtcNow)
        );

        // The same name, an item already checked, and an item already there: nothing EF can see.
        await ChangeAsync(list.Id, loaded =>
        {
            loaded.Rename(loaded.Name);
            loaded.SetItemChecked(itemId, true, loaded.OwnerId, DateTimeOffset.UtcNow);
            AddMilk(loaded, itemId);
        });

        (await ReloadAsync(list.Id)).Version.ShouldBe(3);
    }

    [Fact]
    public async Task RaisesTheVersionForAnItemOnlyChangeEvenWhenTheClockHasNotMoved()
    {
        var frozen = new FixedTimeProvider(
            new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero)
        );
        await using var services = await PostgresDatabaseFixture.ServicesForAsync(
            DbContext.Database.GetConnectionString()!,
            services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(frozen))
        );
        var list = await SavedListAsync();

        for (var i = 0; i < 2; i++)
        {
            using var scope = services.CreateScope();
            var (lists, loaded) = await LoadAsync(scope, list.Id);
            AddMilk(loaded, ShoppingListItemId.New());
            await lists.SaveChangesAsync(CancellationToken);
        }

        (await ReloadAsync(list.Id)).Version.ShouldBe(3);
    }

    [Fact]
    public async Task ConflictsWhenAStaleCopyAddsAnItem()
    {
        var list = await SavedListAsync();
        using var first = NewScope();
        using var second = NewScope();
        var (firstLists, firstCopy) = await LoadAsync(first, list.Id);
        var (secondLists, secondCopy) = await LoadAsync(second, list.Id);

        AddMilk(firstCopy, ShoppingListItemId.New());
        await firstLists.SaveChangesAsync(CancellationToken);

        AddMilk(secondCopy, ShoppingListItemId.New());
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            secondLists.SaveChangesAsync(CancellationToken)
        );
        (await ReloadAsync(list.Id)).Items.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ConflictsWhenAStaleCopyIsDeleted()
    {
        var list = await SavedListAsync();
        using var first = NewScope();
        using var second = NewScope();
        var (firstLists, firstCopy) = await LoadAsync(first, list.Id);
        var (secondLists, secondCopy) = await LoadAsync(second, list.Id);

        firstCopy.Rename(ShoppingListName.From("Party"));
        await firstLists.SaveChangesAsync(CancellationToken);

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            secondLists.DeleteAsync(secondCopy, CancellationToken)
        );
    }

    [Fact]
    public async Task ConflictsWhenAStaleCopyAddsAnInvitation()
    {
        // Two invitations racing for the list's last place: only one is saved, link and all.
        var list = await SavedListAsync();
        using var first = NewScope();
        using var second = NewScope();
        var (_, firstCopy) = await LoadAsync(first, list.Id);
        var (_, secondCopy) = await LoadAsync(second, list.Id);

        var firstInvitation = await InviteAsync(first, firstCopy);

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            InviteAsync(second, secondCopy)
        );
        using var check = NewScope();
        var stored = await check
            .ServiceProvider.GetRequiredService<IRepository<ShoppingList>>()
            .FirstOrDefaultAsync(
                new ShoppingListWithInvitationsSpecification(list.Id),
                CancellationToken
            );
        stored!.Version.ShouldBe(2);
        stored.Invitations.ShouldHaveSingleItem().InvitationId.ShouldBe(firstInvitation.Id);
    }

    /// <summary>Links a new invitation to the list and saves both at once, as the use case does.</summary>
    private static async Task<Invitation> InviteAsync(IServiceScope scope, ShoppingList list)
    {
        var invitation = NewInvitation(list.OwnerId);
        list.AddInvitation(invitation.Id);
        await scope
            .ServiceProvider.GetRequiredService<IRepository<Invitation>>()
            .AddAsync(invitation, CancellationToken);
        return invitation;
    }

    private static Invitation NewInvitation(UserId invitedBy) =>
        Invitation.Create(
            "t0ken",
            RandomNumberGenerator.GetBytes(32),
            invitedBy,
            null,
            null,
            2,
            DateTimeOffset.UtcNow
        );

    [Fact]
    public async Task StoresAHigherInvitationVersionWhenItIsUsed()
    {
        var list = await SavedListAsync();
        var invitation = NewInvitation(list.OwnerId);
        await GetRepository<Invitation>().AddAsync(invitation, CancellationToken);

        using (var scope = NewScope())
        {
            var invitations = scope.ServiceProvider.GetRequiredService<IRepository<Invitation>>();
            var loaded = await invitations.GetByIdAsync(invitation.Id, CancellationToken);
            loaded!.Use(DateTimeOffset.UtcNow);
            await invitations.SaveChangesAsync(CancellationToken);
        }

        using var check = NewScope();
        var stored = await check
            .ServiceProvider.GetRequiredService<IRepository<Invitation>>()
            .GetByIdAsync(invitation.Id, CancellationToken);
        stored!.Version.ShouldBe(2);
        stored.Uses.ShouldBe(1);
    }

    private static void AddMilk(ShoppingList list, ShoppingListItemId id) =>
        list.AddItem(
            id,
            ShoppingListItemName.From("Milk"),
            null,
            null,
            null,
            list.OwnerId,
            DateTimeOffset.UtcNow
        );

    private async Task<ShoppingList> SavedListAsync()
    {
        var owner = NewUser();
        await GetRepository<User>().AddAsync(owner, CancellationToken);
        var list = ShoppingList.Create(
            owner.Id,
            ShoppingListName.From("Groceries"),
            Currency.BRL,
            null
        );
        await GetRepository<ShoppingList>().AddAsync(list, CancellationToken);
        return list;
    }

    private static async Task<(IRepository<ShoppingList> Lists, ShoppingList List)> LoadAsync(
        IServiceScope scope,
        ShoppingListId id
    )
    {
        var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
        var list = await lists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(id),
            CancellationToken
        );
        return (lists, list.ShouldNotBeNull());
    }

    /// <summary>Loads the list in another scope (another request), changes it and saves.</summary>
    private async Task ChangeAsync(ShoppingListId id, Action<ShoppingList> change)
    {
        using var scope = NewScope();
        var (lists, loaded) = await LoadAsync(scope, id);
        change(loaded);
        await lists.SaveChangesAsync(CancellationToken);
    }

    private async Task<ShoppingList> ReloadAsync(ShoppingListId id)
    {
        using var scope = NewScope();
        var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
        return (
            await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(id),
                CancellationToken
            )
        ).ShouldNotBeNull();
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private readonly DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
