using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListsGet(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ListsOnlyTheCallersListsInTheStatusAskedFor()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var (_, other) = await factory.CreateSignedInSessionAsync();
        await CreateAsync(other, "Not mine");
        var active = await WithCheckedItemAsync(session);
        var shopped = await WithCheckedItemAsync(session);
        await session.Client.PostAsync(
            $"/lists/{shopped.Id}/complete",
            Body(new { shoppedOn = "2026-11-10" }),
            TestContext.Current.CancellationToken
        );

        var activePage = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/lists"
        );
        var history = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/lists?status=Completed"
        );

        var summary = activePage.Items.ShouldHaveSingleItem();
        summary.Id.ShouldBe(active.Id);
        summary.ItemCount.ShouldBe(2);
        summary.CheckedItemCount.ShouldBe(1);
        summary.PlannedTotal.ShouldBe(16.50m);
        summary.CartTotal.ShouldBe(4.50m);
        var completed = history.Items.ShouldHaveSingleItem();
        completed.ShoppedOn.ShouldBe(new DateOnly(2026, 11, 10));
        completed.PlannedTotal.ShouldBe(4.50m);
    }

    [Fact]
    public async Task SortsTheHistoryByTheDayShoppedNewestFirst()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        foreach (var day in new[] { "2026-11-01", "2026-11-15", "2026-11-08" })
        {
            var list = await WithCheckedItemAsync(session);
            await session.Client.PostAsync(
                $"/lists/{list.Id}/complete",
                Body(new { shoppedOn = day }),
                TestContext.Current.CancellationToken
            );
        }

        var history = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/lists?status=Completed"
        );

        history.Items.Select(list => list.ShoppedOn!.Value.Day).ShouldBe([15, 8, 1]);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnUnknownStatus()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureBadRequestAsync("/lists?status=Lost");
    }
}
