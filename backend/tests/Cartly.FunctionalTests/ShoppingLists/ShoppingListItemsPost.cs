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

    // Decimal literals, not InlineData: an attribute can only hold a double, and converting
    // 5.99 to decimal can give 5.9900000000000002131628207280, which the API rejects.
    public static TheoryData<decimal, string, decimal, decimal> Receipts() =>
        new() { { 2.083m, "Kilogram", 5.99m, 12.48m }, { 2m, "Piece", 5.99m, 11.98m } };

    [Theory]
    [MemberData(nameof(Receipts))]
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

    /// <summary>
    /// An item's id is its key across every list, so an id another list already uses is refused
    /// with a 409, never a failed insert (a 500).
    /// </summary>
    [Fact]
    public async Task ReturnsConflictGivenAnItemIdAnotherListUses()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var first = await CreateAsync(session);
        var second = await CreateAsync(session);
        var itemId = Guid.CreateVersion7();
        await AddItemAsync(session, first.Id, new { itemId, name = "Milk" });

        var response = await session.Client.PostAsync(
            $"/shopping-lists/{second.Id}/items",
            Body(new { itemId, name = "Milk" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ProblemDetail.OfAsync(response)).ShouldBe(
            "This item id is already used. Add the item with a new id."
        );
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

    /// <summary>
    /// The handler's own check, past the validator: a domain validation error has no field
    /// (result union types), so it's a 400 whose detail says what's wrong.
    /// </summary>
    [Fact]
    public async Task RefusesAUnitWithoutAQuantity()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        using var body = new StringContent(
            """{ "name": "Ham", "unit": "Kilogram" }""",
            System.Text.Encoding.UTF8,
            "application/json"
        );

        var response = await session.Client.PostAsync(
            $"/shopping-lists/{list.Id}/items",
            body,
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>())
            .GetProperty("detail")
            .GetString()
            .ShouldBe("A unit needs a quantity.");
    }
}
