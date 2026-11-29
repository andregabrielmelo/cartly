using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListItemPatch(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ChangesOnlyTheFieldsSent()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(
            session,
            list.Id,
            new
            {
                name = "Milk",
                note = "Lactose free",
                quantity = 2m,
                priceAmount = 4.50m,
            }
        );

        var changed = await session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { quantity = 3m, clearNote = true })
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.Name.ShouldBe("Milk");
        item.Note.ShouldBeNull();
        item.Quantity.ShouldBe(3m);
        item.LineTotal.ShouldBe(13.50m);
    }

    [Fact]
    public async Task ReturnsConflictRenamingAnItemOnACompletedList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);
        await session.Client.PostAsync(
            $"/lists/{list.Id}/complete",
            Body(new { shoppedOn = "2026-11-17" }),
            TestContext.Current.CancellationToken
        );

        var response = await session.Client.PatchAsync(
            $"/lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { name = "Renamed" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}
