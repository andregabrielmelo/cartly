using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListGetById(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsTheListWithItsItemsTotalsAndETag()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();
        var created = await WithCheckedItemAsync(session);

        var response = await session.Client.GetAsync(
            $"/shopping-lists/{created.Id}",
            TestContext.Current.CancellationToken
        );

        response.EnsureSuccessStatusCode();
        response.Headers.ETag!.Tag.ShouldBe($"\"{created.Version}\"");
        var list = await GetAsync(session, created.Id);
        list.Items.Select(item => item.Name).ShouldBe(["Milk", "Eggs"]);
        list.Totals.Total.ShouldBe(16.50m);
        list.Totals.CartTotal.ShouldBe(4.50m);
        list.Owner.ShouldBe(new UserSummaryRecord(me.Id.Value, me.Name.Value));
        list.Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await stranger.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{list.Id}");
    }

    [Fact]
    public async Task ReturnsNotFoundForAnUnknownList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{Guid.CreateVersion7()}");
    }
}
