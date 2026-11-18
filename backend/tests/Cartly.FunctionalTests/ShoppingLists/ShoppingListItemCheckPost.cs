using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListItemCheckPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ChecksAndUnchecksAnItem()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });
        var itemId = list.Items[0].Id;

        var checkedList = await CheckAsync(session, list.Id, itemId);
        checkedList.Items[0].State.ShouldBe("InCart");
        checkedList.Items[0].CheckedBy.ShouldBe(me.Id.Value);

        var unchecked_ =
            await session.Client.PostAndDeserializeAsync<Web.Endpoints.ShoppingLists.ShoppingListRecord>(
                $"/lists/{list.Id}/items/{itemId}/uncheck",
                null
            );
        unchecked_.Items[0].State.ShouldBe("ToBuy");
    }

    [Fact]
    public async Task ChecksTwoItemsAtTheSameTimeWithoutLosingEither()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });
        list = await AddItemAsync(session, list.Id, new { name = "Bread" });

        // Both writes load the same version; the one that saves second retries on fresh data.
        var responses = await Task.WhenAll(
            list.Items.Select(item =>
                session.Client.PostAsync(
                    $"/lists/{list.Id}/items/{item.Id}/check",
                    null,
                    TestContext.Current.CancellationToken
                )
            )
        );

        responses.ShouldAllBe(response => response.IsSuccessStatusCode);
        (await GetAsync(session, list.Id)).Items.ShouldAllBe(item => item.State == "InCart");
    }

    [Fact]
    public async Task ReturnsNotFoundForAnUnknownItem()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        await session.Client.PostAndEnsureNotFoundAsync(
            $"/lists/{list.Id}/items/{Guid.CreateVersion7()}/check",
            null
        );
    }
}
