using Ardalis.Result;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Cartly.UseCases.Invitations;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// <c>TimestampInterceptor</c> sets <see cref="IHasTimestamps"/> before each save, and moves an
/// aggregate root's <c>UpdatedAtUtc</c> when only an entity inside it changed. The version checks
/// here only confirm the root's row was written; the version itself is the aggregate's
/// (<c>OptimisticLockInterceptorSavingChanges</c>, ADR 024).
/// </summary>
public class TimestampInterceptorSavingChanges(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SetsBothTimestampsOnANewList()
    {
        var before = DateTimeOffset.UtcNow;

        var list = await SavedListAsync();

        var saved = await ReloadAsync(list.Id);
        saved.CreatedAtUtc.ShouldBeGreaterThanOrEqualTo(before.AddSeconds(-1));
        saved.UpdatedAtUtc.ShouldBe(saved.CreatedAtUtc);
    }

    [Fact]
    public async Task MovesUpdatedAtForwardAndKeepsCreatedAtWhenTheListChanges()
    {
        var list = await SavedListAsync();
        var original = await ReloadAsync(list.Id);

        await ChangeAsync(
            list.Id,
            loaded =>
            {
                loaded.Rename(ShoppingListName.From("Party"));
                return Result.Success();
            }
        );

        var renamed = await ReloadAsync(list.Id);
        renamed.CreatedAtUtc.ShouldBe(original.CreatedAtUtc);
        renamed.UpdatedAtUtc.ShouldBeGreaterThan(original.UpdatedAtUtc);
        renamed.Version.ShouldNotBe(original.Version);
    }

    [Fact]
    public async Task UpdatesTheListRowWhenOnlyAnItemIsAdded()
    {
        var list = await SavedListAsync();
        var original = await ReloadAsync(list.Id);

        await ChangeAsync(list.Id, AddMilk);

        var changed = await ReloadAsync(list.Id);
        changed.Items.ShouldHaveSingleItem();
        changed.Version.ShouldNotBe(original.Version);
        changed.UpdatedAtUtc.ShouldBeGreaterThan(original.UpdatedAtUtc);
    }

    [Fact]
    public async Task UpdatesTheListRowWhenOnlyAnItemChangesOrIsRemoved()
    {
        var list = await SavedListAsync();
        await ChangeAsync(list.Id, AddMilk);
        var withItem = await ReloadAsync(list.Id);
        var itemId = withItem.Items.Single().Id;

        await ChangeAsync(
            list.Id,
            loaded => loaded.SetItemChecked(itemId, true, loaded.OwnerId, DateTimeOffset.UtcNow)
        );
        var checkedItem = await ReloadAsync(list.Id);
        await ChangeAsync(
            list.Id,
            loaded =>
            {
                loaded.RemoveItem(itemId);
                return Result.Success();
            }
        );
        var removed = await ReloadAsync(list.Id);

        checkedItem.Version.ShouldNotBe(withItem.Version);
        removed.Items.ShouldBeEmpty();
        removed.Version.ShouldNotBe(checkedItem.Version);
    }

    [Fact]
    public async Task UpdatesTheListRowWhenAMemberIsAdded()
    {
        var list = await SavedListAsync();
        var original = await ReloadAsync(list.Id);
        var member = NewUser();
        await GetRepository<User>().AddAsync(member, CancellationToken);

        await ChangeAsync(list.Id, loaded => loaded.AddMember(member.Id, DateTimeOffset.UtcNow));

        (await ReloadAsync(list.Id)).Version.ShouldNotBe(original.Version);
    }

    [Fact]
    public async Task LeavesTheListAloneWhenItsInvitationChanges()
    {
        var list = await SavedListAsync();
        var invitation = ListInvitation
            .Create(
                InvitationTokens.New().Hash,
                list.Id,
                list.OwnerId,
                null,
                null,
                null,
                DateTimeOffset.UtcNow
            )
            .Value;
        await GetRepository<ListInvitation>().AddAsync(invitation, CancellationToken);
        var original = await ReloadAsync(list.Id);

        using (var scope = NewScope())
        {
            var invitations = scope.ServiceProvider.GetRequiredService<
                IRepository<ListInvitation>
            >();
            var loaded = await invitations.GetByIdAsync(invitation.Id, CancellationToken);
            loaded!.Revoke(DateTimeOffset.UtcNow);
            await invitations.SaveChangesAsync(CancellationToken);
        }

        (await ReloadAsync(list.Id)).Version.ShouldBe(original.Version);
    }

    [Fact]
    public async Task SetsUpdatedAtToTheSavesTimeEvenWhenTheClockHasNotMoved()
    {
        var frozen = new FixedTimeProvider(
            new DateTimeOffset(2026, 11, 18, 12, 0, 0, TimeSpan.Zero)
        );
        await using var services = await PostgresDatabaseFixture.ServicesForAsync(
            DbContext.Database.GetConnectionString()!,
            new RecordingEmailSender(),
            services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(frozen))
        );
        var list = await SavedListAsync();
        var updates = new List<(DateTimeOffset UpdatedAtUtc, int Version)>();

        for (var i = 0; i < 3; i++)
        {
            using var scope = services.CreateScope();
            var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
            var loaded = await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(list.Id),
                CancellationToken
            );
            AddMilk(loaded!);
            await lists.SaveChangesAsync(CancellationToken);
            updates.Add((loaded!.UpdatedAtUtc, loaded.Version));
        }

        // The clock is frozen, so every save sets the same time; the version still moves, so each
        // save writes the list's row (ADR 024).
        updates.ShouldAllBe(update => update.UpdatedAtUtc == frozen.GetUtcNow());
        updates.Select(update => update.Version).ShouldBe([2, 3, 4]);
    }

    private static Result AddMilk(ShoppingList list) =>
        list.AddItem(
            ShoppingListItemId.New(),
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

    /// <summary>Loads the list in another scope (another request), changes it and saves.</summary>
    private async Task ChangeAsync(ShoppingListId id, Func<ShoppingList, Result> change)
    {
        using var scope = NewScope();
        var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
        var loaded = await lists.FirstOrDefaultAsync(
            new ShoppingListByIdSpecification(id),
            CancellationToken
        );
        change(loaded!).IsSuccess.ShouldBeTrue();
        await lists.SaveChangesAsync(CancellationToken);
    }

    /// <summary>The list as the database has it now, read in a fresh scope.</summary>
    private async Task<ShoppingList> ReloadAsync(ShoppingListId id)
    {
        using var scope = NewScope();
        var lists = scope.ServiceProvider.GetRequiredService<IRepository<ShoppingList>>();
        return (
            await lists.FirstOrDefaultAsync(
                new ShoppingListByIdSpecification(id),
                CancellationToken
            )
        )!;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        private readonly DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;
    }
}
