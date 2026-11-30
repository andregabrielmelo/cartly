using Ardalis.Result;
using Cartly.Core.Aggregates.ListInvitationAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Aggregates.ShoppingListAggregate.Specifications;
using Cartly.Core.Enumerations;
using Cartly.UseCases.Invitations;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// Application-managed aggregate versions (ADR 024) against Postgres: a change anywhere in the
/// aggregate stores a higher version on the root's row, and a save from a stale copy is a
/// <see cref="ConcurrencyConflictException"/>, even when only an item changed.
/// </summary>
public class AggregateVersionSave(PostgresDatabaseFixture database)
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

        await ChangeAsync(
            list.Id,
            loaded => loaded.SetItemChecked(itemId, true, loaded.OwnerId, DateTimeOffset.UtcNow)
        );
        (await ReloadAsync(list.Id)).Version.ShouldBe(3);

        await ChangeAsync(
            list.Id,
            loaded =>
            {
                loaded.RemoveItem(itemId);
                return Result.Success();
            }
        );
        (await ReloadAsync(list.Id)).Version.ShouldBe(4);
    }

    [Fact]
    public async Task ConflictsWhenAStaleCopyAddsAnItem()
    {
        var list = await SavedListAsync();
        using var first = NewScope();
        using var second = NewScope();
        var (firstLists, firstCopy) = await LoadAsync(first, list.Id);
        var (secondLists, secondCopy) = await LoadAsync(second, list.Id);

        AddMilk(firstCopy, ShoppingListItemId.New()).IsSuccess.ShouldBeTrue();
        await firstLists.SaveChangesAsync(CancellationToken);

        AddMilk(secondCopy, ShoppingListItemId.New()).IsSuccess.ShouldBeTrue();
        await Should.ThrowAsync<ConcurrencyConflictException>(() =>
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

        await Should.ThrowAsync<ConcurrencyConflictException>(() =>
            secondLists.DeleteAsync(secondCopy, CancellationToken)
        );
    }

    [Fact]
    public async Task StoresAHigherInvitationVersionWhenItIsUsed()
    {
        var list = await SavedListAsync();
        var invitation = ListInvitation
            .Create(
                InvitationTokens.New().Hash,
                list.Id,
                list.OwnerId,
                null,
                null,
                2,
                DateTimeOffset.UtcNow
            )
            .Value;
        await GetRepository<ListInvitation>().AddAsync(invitation, CancellationToken);

        using (var scope = NewScope())
        {
            var invitations = scope.ServiceProvider.GetRequiredService<
                IRepository<ListInvitation>
            >();
            var loaded = await invitations.GetByIdAsync(invitation.Id, CancellationToken);
            loaded!.Use(DateTimeOffset.UtcNow).IsSuccess.ShouldBeTrue();
            await invitations.SaveChangesAsync(CancellationToken);
        }

        using var check = NewScope();
        var stored = await check
            .ServiceProvider.GetRequiredService<IRepository<ListInvitation>>()
            .GetByIdAsync(invitation.Id, CancellationToken);
        stored!.Version.ShouldBe(2);
        stored.Uses.ShouldBe(1);
    }

    private static Result AddMilk(ShoppingList list, ShoppingListItemId id) =>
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
    private async Task ChangeAsync(ShoppingListId id, Func<ShoppingList, Result> change)
    {
        using var scope = NewScope();
        var (lists, loaded) = await LoadAsync(scope, id);
        change(loaded).IsSuccess.ShouldBeTrue();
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
}
