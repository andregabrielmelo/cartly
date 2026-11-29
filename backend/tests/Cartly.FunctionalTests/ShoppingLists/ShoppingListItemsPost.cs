using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListItemsPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task AddsAPricedItemWithItsLineTotal()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var changed = await AddItemAsync(
            session,
            list.Id,
            new
            {
                name = "Apples",
                category = "produce",
                quantity = 1.5m,
                unit = "Kilogram",
                priceAmount = 9.99m,
            }
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.Category.ShouldBe("Produce");
        item.Unit.ShouldBe("Kilogram");
        item.LineTotal.ShouldBe(14.99m);
        item.PricePerBaseUnit.ShouldBe(9.99m);
        item.State.ShouldBe("ToBuy");
    }

    [Fact]
    public async Task IsIdempotentOnTheClientsItemId()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        var itemId = Guid.CreateVersion7();

        await AddItemAsync(session, list.Id, new { itemId, name = "Milk" });
        var again = await AddItemAsync(session, list.Id, new { itemId, name = "Milk" });

        again.Items.ShouldHaveSingleItem().Id.ShouldBe(itemId);
    }

    [Theory]
    [InlineData("""{ "name": "Milk", "quantity": 1.5, "unit": "Piece" }""")]
    [InlineData("""{ "name": "Milk", "priceAmount": 1.999 }""")]
    [InlineData("""{ "name": "Milk", "unit": "Bushel", "quantity": 1 }""")]
    public async Task ReturnsBadRequestGivenInvalidData(string json)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        await session.Client.PostAndEnsureBadRequestAsync(
            $"/lists/{list.Id}/items",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        );
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await stranger.Client.PostAndEnsureNotFoundAsync(
            $"/lists/{list.Id}/items",
            Body(new { name = "Intruder" })
        );
    }
}
