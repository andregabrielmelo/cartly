using Cartly.Core.Aggregates.ShoppingListAggregate;
using Cartly.Core.Enumerations;
using Cartly.UseCases;
using Cartly.UseCases.ShoppingLists;
using Cartly.UseCases.ShoppingLists.List;
using Cartly.UseCases.Sorting;

namespace Cartly.IntegrationTests.Data;

/// <summary>
/// The lists query against Postgres: which lists a user sees, the search over name and store
/// (<c>unaccent</c> and <c>ILIKE</c>), each order, the paging and the items' counts and sums.
/// Each test has an owner of its own, so it sees only its lists.
/// </summary>
public class ListShoppingListsQueryServiceList(PostgresDatabaseFixture database)
    : BaseEfRepoTestFixture(database)
{
    private static readonly SortOrder<ShoppingListSortField> NewestFirst = new(
        ShoppingListSortField.Updated,
        Descending: true
    );

    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ListsOwnedAndSharedListsButNotOthers()
    {
        var owner = await AddOwnerAsync();
        var someoneElse = await AddOwnerAsync();
        var mine = await AddListAsync(owner, "Mine");
        await AddListAsync(someoneElse, "Theirs");
        var shared = ShoppingList.Create(
            someoneElse.Id,
            ShoppingListName.From("Shared"),
            Currency.BRL,
            store: null
        );
        shared.AddMember(owner.Id, DateTimeOffset.UtcNow);
        await GetRepository<ShoppingList>().AddAsync(shared, CancellationToken);

        var page = await ListAsync(owner, new(ShoppingListSortField.Name), string.Empty);

        page.Items.Select(list => list.Id).ShouldBe([mine.Id, shared.Id]);
        page.Items.Select(list => list.YourRole)
            .ShouldBe([ShoppingListRole.Owner, ShoppingListRole.Member]);
        page.Items[1].OwnerName.ShouldBe(someoneElse.Name);
        page.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task ListsEveryListGivenNoSearch()
    {
        var owner = await AddOwnerAsync();
        await AddListAsync(owner, "One");
        await AddListAsync(owner, "Two", store: "Extra");

        var page = await ListAsync(owner, NewestFirst, string.Empty);

        page.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task TreatsABlankSearchAsNone()
    {
        var owner = await AddOwnerAsync();
        await AddListAsync(owner, "One");
        await AddListAsync(owner, "Two", store: "Extra");

        var page = await ListAsync(owner, NewestFirst, "   ");

        page.Items.Count.ShouldBe(2);
        page.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task TakesWildcardsAndBackslashesInTheSearchLiterally()
    {
        var owner = await AddOwnerAsync();
        var percent = await AddListAsync(owner, "100%");
        await AddListAsync(owner, "1000");
        var underscore = await AddListAsync(owner, "a_b");
        await AddListAsync(owner, "axb");
        var backslash = await AddListAsync(owner, @"a");

        (await ListAsync(owner, NewestFirst, "100%"))
            .Items.Select(list => list.Id)
            .ShouldBe([percent.Id]);
        (await ListAsync(owner, NewestFirst, "a_b"))
            .Items.Select(list => list.Id)
            .ShouldBe([underscore.Id]);
        (await ListAsync(owner, NewestFirst, @"a"))
            .Items.Select(list => list.Id)
            .ShouldBe([backslash.Id]);
    }

    [Fact]
    public async Task CountsAndSumsTheItems()
    {
        var owner = await AddOwnerAsync();
        var empty = await AddListAsync(owner, "Empty");
        var list = ShoppingList.Create(
            owner.Id,
            ShoppingListName.From("Full"),
            Currency.BRL,
            store: null
        );
        var checkedPriced = AddItem(list, owner, 2.50m);
        AddItem(list, owner, 3m);
        var checkedUnpriced = AddItem(list, owner, price: null);
        Check(list, owner, checkedPriced);
        Check(list, owner, checkedUnpriced);
        await GetRepository<ShoppingList>().AddAsync(list, CancellationToken);

        var page = await ListAsync(owner, new(ShoppingListSortField.Name), string.Empty);

        var none = page.Items.Single(summary => summary.Id == empty.Id);
        none.ItemCount.ShouldBe(0);
        none.CheckedItemCount.ShouldBe(0);
        none.PricedItemCount.ShouldBe(0);
        none.Total.ShouldBe(0m);
        none.CartTotal.ShouldBe(0m);
        var full = page.Items.Single(summary => summary.Id == list.Id);
        full.ItemCount.ShouldBe(3);
        full.CheckedItemCount.ShouldBe(2);
        full.PricedItemCount.ShouldBe(2);
        full.Total.ShouldBe(5.50m);
        full.CartTotal.ShouldBe(2.50m);
    }

    [Fact]
    public async Task SearchesNamesAndStoresIgnoringCaseAndAccents()
    {
        var owner = await AddOwnerAsync();
        var fair = await AddListAsync(owner, "Feira", store: "Pão de Açúcar");
        var water = await AddListAsync(owner, "Água");
        await AddListAsync(owner, "Party", store: "Extra");

        (await ListAsync(owner, NewestFirst, "ACUCAR"))
            .Items.Select(list => list.Id)
            .ShouldBe([fair.Id]);
        (await ListAsync(owner, NewestFirst, "agua"))
            .Items.Select(list => list.Id)
            .ShouldBe([water.Id]);
        (await ListAsync(owner, NewestFirst, "agua")).TotalCount.ShouldBe(1);
    }

    [Fact]
    public async Task ListsTheMostRecentlyChangedFirst()
    {
        var owner = await AddOwnerAsync();
        var older = await AddListAsync(owner, "Older");
        var newer = await AddListAsync(owner, "Newer");

        var page = await ListAsync(owner, NewestFirst, string.Empty);

        page.Items.Select(list => list.Id).ShouldBe([newer.Id, older.Id]);
    }

    [Fact]
    public async Task SortsListsWithoutAStoreLastEitherWay()
    {
        var owner = await AddOwnerAsync();
        var storeB = await AddListAsync(owner, "One", store: "B");
        var noStore = await AddListAsync(owner, "Two");
        var storeA = await AddListAsync(owner, "Three", store: "A");

        var ascending = await ListAsync(owner, new(ShoppingListSortField.Store), string.Empty);
        var descending = await ListAsync(
            owner,
            new(ShoppingListSortField.Store, Descending: true),
            string.Empty
        );

        ascending.Items.Select(list => list.Id).ShouldBe([storeA.Id, storeB.Id, noStore.Id]);
        descending.Items.Select(list => list.Id).ShouldBe([storeB.Id, storeA.Id, noStore.Id]);
    }

    [Fact]
    public async Task SortsByUpdatedBothWays()
    {
        var owner = await AddOwnerAsync();
        var older = await AddListAsync(owner, "Older");
        var newer = await AddListAsync(owner, "Newer");

        var ascending = await ListAsync(owner, new(ShoppingListSortField.Updated), string.Empty);
        var descending = await ListAsync(owner, NewestFirst, string.Empty);

        ascending.Items.Select(list => list.Id).ShouldBe([older.Id, newer.Id]);
        descending.Items.Select(list => list.Id).ShouldBe([newer.Id, older.Id]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PagesEqualValuesWithoutRepeatsOrGaps(bool descending)
    {
        var owner = await AddOwnerAsync();
        var lists = new List<ShoppingList>();
        for (var i = 0; i < 5; i++)
        {
            lists.Add(await AddListAsync(owner, "Same name"));
        }
        var byName = new SortOrder<ShoppingListSortField>(ShoppingListSortField.Name, descending);

        var seen = new List<ShoppingListId>();
        for (var page = 1; page <= 3; page++)
        {
            seen.AddRange(
                (await ListAsync(owner, byName, string.Empty, page, 2)).Items.Select(list =>
                    list.Id
                )
            );
        }

        // Postgres and .NET order uuids differently, so compare the ids as a set.
        seen.ShouldBeUnique();
        seen.ShouldBe(lists.Select(list => list.Id), ignoreOrder: true);
    }

    [Fact]
    public async Task RefusesAnUnknownSortField()
    {
        var owner = await AddOwnerAsync();

        await Should.ThrowAsync<ArgumentOutOfRangeException>(() =>
            ListAsync(owner, new((ShoppingListSortField)99), string.Empty)
        );
    }

    [Fact]
    public async Task SortsByNameBothWays()
    {
        var owner = await AddOwnerAsync();
        var bread = await AddListAsync(owner, "Bread");
        var apples = await AddListAsync(owner, "Apples");

        var ascending = await ListAsync(owner, new(ShoppingListSortField.Name), string.Empty);
        var descending = await ListAsync(
            owner,
            new(ShoppingListSortField.Name, Descending: true),
            string.Empty
        );

        ascending.Items.Select(list => list.Id).ShouldBe([apples.Id, bread.Id]);
        descending.Items.Select(list => list.Id).ShouldBe([bread.Id, apples.Id]);
    }

    private async Task<User> AddOwnerAsync()
    {
        var owner = NewUser();
        await GetRepository<User>().AddAsync(owner, CancellationToken);
        return owner;
    }

    private async Task<ShoppingList> AddListAsync(User owner, string name, string? store = null)
    {
        var list = ShoppingList.Create(
            owner.Id,
            ShoppingListName.From(name),
            Currency.BRL,
            store is null ? null : StoreName.From(store)
        );
        await GetRepository<ShoppingList>().AddAsync(list, CancellationToken);
        return list;
    }

    /// <summary>Adds an item priced in the list's currency, or unpriced, and returns its id.</summary>
    private static ShoppingListItemId AddItem(ShoppingList list, User owner, decimal? price)
    {
        var id = ShoppingListItemId.New();
        list.AddItem(
            id,
            ShoppingListItemName.From("Item"),
            null,
            null,
            price is null ? null : Money.Create(price.Value, list.Currency).ShouldSucceed(),
            owner.Id,
            DateTimeOffset.UtcNow
        );
        return id;
    }

    private static void Check(ShoppingList list, User owner, ShoppingListItemId id) =>
        list.SetItemChecked(id, true, owner.Id, DateTimeOffset.UtcNow);

    private Task<PagedResult<ShoppingListSummaryDto>> ListAsync(
        User owner,
        SortOrder<ShoppingListSortField> sort,
        string search,
        int page = 1,
        int perPage = 10
    ) =>
        Services
            .GetRequiredService<IListShoppingListsQueryService>()
            .ListAsync(owner.Id, page, perPage, sort, search, CancellationToken);
}
