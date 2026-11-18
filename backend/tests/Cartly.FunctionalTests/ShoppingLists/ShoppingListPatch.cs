using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListPatch(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ChangesOnlyTheFieldsSent()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session, extra: new { name = "Weekly", store = "Market" });

        var changed = await session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}",
            Body(new { name = "Party", budget = 120.50m })
        );

        changed.Name.ShouldBe("Party");
        changed.Store.ShouldBe("Market");
        changed.Budget.ShouldBe(120.50m);
        changed.Version.ShouldNotBe(list.Version);
    }

    [Fact]
    public async Task AppliesTheChangeGivenTheCurrentETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var response = await session.Client.SendAsync(
            WithIfMatch(
                HttpMethod.Patch,
                $"/lists/{list.Id}",
                $"\"{list.Version}\"",
                new { name = "New" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReturnsPreconditionFailedGivenAStaleETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Milk" });

        var response = await session.Client.SendAsync(
            WithIfMatch(
                HttpMethod.Patch,
                $"/lists/{list.Id}",
                $"\"{list.Version}\"",
                new { name = "New" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await GetAsync(session, list.Id)).Name.ShouldBe("Groceries");
    }

    [Fact]
    public async Task ReturnsConflictChangingTheCurrencyOfAPricedList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Milk", priceAmount = 4.50m });

        var response = await session.Client.PatchAsync(
            $"/lists/{list.Id}",
            Body(new { currency = "USD" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await stranger.Client.PatchAsync(
            $"/lists/{list.Id}",
            Body(new { name = "Mine now" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
