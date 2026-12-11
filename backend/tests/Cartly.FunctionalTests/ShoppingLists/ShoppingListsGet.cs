using System.Text.Json;
using Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListsGet(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ListsOnlyTheCallersListsWithTheirTotals()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var (_, other) = await factory.CreateSignedInSessionAsync();
        await CreateAsync(other, "Not mine");
        var mine = await WithCheckedItemAsync(session);

        var page = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/shopping-lists"
        );

        var summary = page.Items.ShouldHaveSingleItem();
        summary.Id.ShouldBe(mine.Id);
        summary.YourRole.ShouldBe("Owner");
        summary.ItemCount.ShouldBe(2);
        summary.CheckedItemCount.ShouldBe(1);
        summary.PricedItemCount.ShouldBe(2);
        summary.Total.ShouldBe(16.50m);
        summary.CartTotal.ShouldBe(4.50m);
    }

    [Fact]
    public async Task SortsTheMostRecentlyChangedFirst()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var first = await CreateAsync(session, "First");
        await CreateAsync(session, "Second");
        await AddItemAsync(session, first.Id, new { name = "Milk" });

        var page = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/shopping-lists"
        );

        page.Items.Select(list => list.Name).ShouldBe(["First", "Second"]);
    }

    [Fact]
    public async Task CountsOnlyTheCallersListsAcrossPages()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var (_, other) = await factory.CreateSignedInSessionAsync();
        await CreateAsync(other, "Not mine");
        await CreateAsync(session, "First");
        await CreateAsync(session, "Second");
        await CreateAsync(session, "Third");

        var page = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/shopping-lists?per_page=2"
        );

        page.Items.Count.ShouldBe(2);
        page.TotalCount.ShouldBe(3);
        page.TotalPages.ShouldBe(2);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnInvalidPage()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureBadRequestAsync("/shopping-lists?page=0");
    }

    [Fact]
    public async Task SearchesAndSortsBeforePaging()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        // The names differ after the same accented word, so their order doesn't depend on how
        // the database's collation orders accented letters.
        await CreateAsync(session, "Água coco");
        await CreateAsync(session, "Bread");
        await CreateAsync(session, "Água mineral");
        await CreateAsync(session, "Água tônica");

        var response = await session.Client.GetAsync(
            "/shopping-lists?q=AGUA&sort=-name&per_page=2&page=2",
            TestContext.Current.CancellationToken
        );
        var page = await response.Content.ReadFromJsonAsync<ShoppingListListResponse>(
            TestContext.Current.CancellationToken
        );

        page.ShouldNotBeNull();
        page.TotalCount.ShouldBe(3);
        page.Items.Select(list => list.Name).ShouldBe(["Água coco"]);
        // The paging links keep the search and the order.
        var links = response.Headers.GetValues("Link").ShouldHaveSingleItem();
        links.ShouldContain("q=AGUA");
        links.ShouldContain("sort=-name");
    }

    [Theory]
    [InlineData("sort=price", "sort")]
    [InlineData("sort=1", "sort")]
    [InlineData("sort=name,store", "sort")]
    public async Task ReturnsBadRequestGivenAnUnknownSort(string query, string field)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.GetAsync(
            $"/shopping-lists?{query}",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe([field]);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenATooLongSearch()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.GetAsync(
            $"/shopping-lists?q={new string('a', 101)}",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["q"]);
    }

    [Fact]
    public async Task ReturnsOnlyTheRequestedFieldsOfEachListAndTheWholePage()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        await CreateAsync(session, "First");
        await CreateAsync(session, "Second");

        var response = await session.Client.GetAsync(
            "/shopping-lists?fields=name,total&per_page=1",
            TestContext.Current.CancellationToken
        );

        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        body.GetProperty("totalCount").GetInt32().ShouldBe(2);
        body.GetProperty("items")
            .EnumerateArray()
            .ShouldHaveSingleItem()
            .EnumerateObject()
            .Select(property => property.Name)
            .ShouldBe(["id", "name", "total"], ignoreOrder: true);
        // The paging links keep the fields.
        response.Headers.GetValues("Link").ShouldHaveSingleItem().ShouldContain("fields=name");
    }

    [Theory]
    [InlineData("fields=items")]
    [InlineData("fields=owner.name")]
    public async Task ReturnsBadRequestGivenAnUnknownField(string query)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.GetAsync(
            $"/shopping-lists?{query}",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["fields"]);
    }
}
