using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListDuplicatePost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ShopsAListAgainWithEveryItemToBuy()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);

        var copy = await session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/duplicate",
            null
        );

        copy.Id.ShouldNotBe(list.Id);
        copy.Items.Select(item => item.Name).ShouldBe(["Milk", "Eggs"]);
        copy.Items.ShouldAllBe(item => item.State == "ToBuy");
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await stranger.Client.PostAndEnsureNotFoundAsync($"/lists/{list.Id}/duplicate", null);
    }
}
