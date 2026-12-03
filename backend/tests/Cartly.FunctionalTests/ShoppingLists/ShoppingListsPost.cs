using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListsPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task CreatesAListInTheGivenCurrency()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.PostAsync(
            "/shopping-lists",
            Body(
                new
                {
                    name = "Weekly",
                    store = "Market",
                    currency = "usd",
                }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        response.Headers.ETag.ShouldNotBeNull();
        var list = (
            await response.Content.ReadFromJsonAsync<Web.Endpoints.ShoppingLists.ShoppingListRecord>(
                TestContext.Current.CancellationToken
            )
        )!;
        list.Name.ShouldBe("Weekly");
        list.OwnerId.ShouldBe(me.Id.Value);
        list.Currency.ShouldBe("USD");
        list.Store.ShouldBe("Market");
        list.Members.ShouldBeEmpty();
        list.Owner.ShouldBeNull(); // names come with a read, not a write
        list.Version.ShouldBe(1);
        list.Totals.Total.ShouldBe(0m);
        response.Headers.Location!.ToString().ShouldBe($"/shopping-lists/{list.Id}");
    }

    [Theory]
    [InlineData("""{ "name": "", "currency": "BRL" }""")]
    [InlineData("""{ "name": "   ", "currency": "BRL" }""")]
    [InlineData("""{ "name": "Weekly" }""")]
    [InlineData("""{ "name": "Weekly", "currency": "" }""")]
    [InlineData("""{ "name": "Weekly", "currency": "GBP" }""")]
    public async Task ReturnsBadRequestGivenInvalidData(string json)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.PostAndEnsureBadRequestAsync(
            "/shopping-lists",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        );
    }

    [Fact]
    public async Task ReturnsUnauthorizedWithoutASession()
    {
        var client = factory.CreateClient();

        await client.PostAndEnsureUnauthorizedAsync("/shopping-lists", Body(new { name = "Nope" }));
    }
}
