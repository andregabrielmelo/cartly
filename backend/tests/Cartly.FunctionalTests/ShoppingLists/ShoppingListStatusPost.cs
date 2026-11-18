using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListStatusPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReopensACompletedList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);
        await session.Client.PostAsync(
            $"/lists/{list.Id}/complete",
            Body(new { shoppedOn = "2026-11-17" }),
            TestContext.Current.CancellationToken
        );

        var reopened = await session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/reopen",
            null
        );

        reopened.Status.ShouldBe("Active");
        reopened.Items.Select(item => item.State).ShouldBe(["InCart", "ToBuy"]);
    }

    [Fact]
    public async Task ArchivesAndRestoresAList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        (
            await session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
                $"/lists/{list.Id}/archive",
                null
            )
        ).Status.ShouldBe("Archived");
        var restored = await session.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/restore",
            null
        );

        restored.Status.ShouldBe("Active");
    }

    [Fact]
    public async Task ReturnsConflictReopeningAnActiveList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var response = await session.Client.PostAsync(
            $"/lists/{list.Id}/reopen",
            null,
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

        await stranger.Client.PostAndEnsureNotFoundAsync($"/lists/{list.Id}/archive", null);
    }
}
