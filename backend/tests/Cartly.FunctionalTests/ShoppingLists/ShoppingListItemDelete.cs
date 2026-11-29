using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListItemDelete(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task RemovesTheItemAndSucceedsAgainOnceItsGone()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });
        var url = $"/shopping-lists/{list.Id}/items/{list.Items[0].Id}";

        (
            await session.Client.DeleteAndDeserializeAsync<ShoppingListRecord>(url)
        ).Items.ShouldBeEmpty();
        (
            await session.Client.DeleteAndDeserializeAsync<ShoppingListRecord>(url)
        ).Items.ShouldBeEmpty();
    }
}
