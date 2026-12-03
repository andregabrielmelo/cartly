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
                quantity = 1.5m,
                unit = "Kilogram",
                unitPrice = 9.99m,
            }
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.Unit.ShouldBe("Kilogram");
        item.LineTotal.ShouldBe(14.99m);
        item.IsChecked.ShouldBeFalse();
    }

    [Theory]
    [InlineData(2.083, "Kilogram", 5.99, 12.48)]
    [InlineData(2, "Piece", 5.99, 11.98)]
    public async Task ComputesTheLineTotalLikeAReceipt(
        decimal quantity,
        string unit,
        decimal unitPrice,
        decimal lineTotal
    )
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var changed = await AddItemAsync(
            session,
            list.Id,
            new
            {
                name = "Potatoes",
                quantity,
                unit,
                unitPrice,
            }
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.UnitPrice.ShouldBe(unitPrice);
        item.LineTotal.ShouldBe(lineTotal);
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
    [InlineData("""{ "name": "Milk", "unitPrice": 1.999 }""")]
    [InlineData("""{ "name": "Milk", "unit": "Bushel", "quantity": 1 }""")]
    public async Task ReturnsBadRequestGivenInvalidData(string json)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        await session.Client.PostAndEnsureBadRequestAsync(
            $"/shopping-lists/{list.Id}/items",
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
            $"/shopping-lists/{list.Id}/items",
            Body(new { name = "Intruder" })
        );
    }

    [Theory]
    [InlineData("""{ "name": "Milk", "unitPrice": 1.999 }""", "unitPrice")]
    [InlineData("""{ "name": "Milk", "quantity": 1.5 }""", "quantity")]
    [InlineData("""{ "name": "Milk", "quantity": 1.5, "unit": "Pack" }""", "quantity")]
    [InlineData("""{ "name": "Ham", "quantity": 0.1234, "unit": "Kilogram" }""", "quantity")]
    [InlineData("""{ "name": "Ham", "unit": "Kilogram" }""", "quantity")]
    public async Task NamesTheFieldOfAnInvalidAmountOrQuantity(string json, string field)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var response = await session.Client.PostAsync(
            $"/shopping-lists/{list.Id}/items",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe([field]);
    }
}
