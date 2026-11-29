using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListsPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task CreatesAnActiveListInTheDefaultCurrency()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.Client.PostAsync(
            "/lists",
            Body(
                new
                {
                    name = "Weekly",
                    store = "Market",
                    budget = 300m,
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
        list.Currency.ShouldBe("BRL");
        list.Status.ShouldBe("Active");
        list.Version.ShouldNotBe(0u);
        list.Totals.BudgetStatus.ShouldBe("Unknown");
        response.Headers.Location!.ToString().ShouldBe($"/lists/{list.Id}");
    }

    [Theory]
    [InlineData("""{ "name": "" }""")]
    [InlineData("""{ "name": "Ok", "currency": "JPY" }""")]
    [InlineData("""{ "name": "Ok", "budget": 0 }""")]
    public async Task ReturnsBadRequestGivenInvalidData(string json)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.PostAndEnsureBadRequestAsync(
            "/lists",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        );
    }

    [Fact]
    public async Task ReturnsUnauthorizedWithoutASession()
    {
        var client = factory.CreateClient();

        await client.PostAndEnsureUnauthorizedAsync("/lists", Body(new { name = "Nope" }));
    }
}
