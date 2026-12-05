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
}
