using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListCompletePost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task CompletesTheTripAndCarriesTheRestOver()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);

        var completed = await session.Client.PostAndDeserializeAsync<CompleteShoppingListResponse>(
            $"/lists/{list.Id}/complete",
            Body(new { shoppedOn = "2026-11-17", carryOver = true })
        );

        completed.List.Status.ShouldBe("Completed");
        completed.List.ShoppedOn.ShouldBe(new DateOnly(2026, 11, 17));
        completed.List.Items.Select(item => item.State).ShouldBe(["Purchased", "NotPurchased"]);
        var carried = await GetAsync(session, completed.CarryOverListId!.Value);
        carried.Status.ShouldBe("Active");
        carried.Items.ShouldHaveSingleItem().Name.ShouldBe("Eggs");
    }

    [Fact]
    public async Task ReturnsConflictWithNothingInTheCart()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Milk" });

        var response = await session.Client.PostAsync(
            $"/lists/{list.Id}/complete",
            Body(new { shoppedOn = "2026-11-17" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ReturnsPreconditionFailedWhenTheListChangedSinceItWasLoaded()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Late addition" });

        var response = await session.Client.SendAsync(
            WithIfMatch(
                HttpMethod.Post,
                $"/lists/{list.Id}/complete",
                $"\"{list.Version}\"",
                new { shoppedOn = "2026-11-17" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await GetAsync(session, list.Id)).Status.ShouldBe("Active");
    }

    [Fact]
    public async Task TakesPriceCorrectionsAfterwards()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);
        await session.Client.PostAsync(
            $"/lists/{list.Id}/complete",
            Body(new { shoppedOn = "2026-11-17" }),
            TestContext.Current.CancellationToken
        );

        var corrected = await session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { priceAmount = 4.99m })
        );

        corrected.Totals.PlannedTotal.ShouldBe(4.99m);
    }
}
