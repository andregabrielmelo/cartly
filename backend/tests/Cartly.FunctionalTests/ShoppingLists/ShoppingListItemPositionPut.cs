using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListItemPositionPut(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task MovesAnItemAfterAnother()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        foreach (var name in new[] { "A", "B", "C" })
        {
            list = await AddItemAsync(session, list.Id, new { name });
        }

        var moved = await session.Client.PutAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/items/{list.Items[2].Id}/position",
            Body(new { afterItemId = list.Items[0].Id })
        );

        moved.Items.Select(item => item.Name).ShouldBe(["A", "C", "B"]);
    }

    [Fact]
    public async Task MovesAnItemToTheTop()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "A" });
        list = await AddItemAsync(session, list.Id, new { name = "B" });

        var moved = await session.Client.PutAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{list.Id}/items/{list.Items[1].Id}/position",
            Body(new { })
        );

        moved.Items.Select(item => item.Name).ShouldBe(["B", "A"]);
    }
}
