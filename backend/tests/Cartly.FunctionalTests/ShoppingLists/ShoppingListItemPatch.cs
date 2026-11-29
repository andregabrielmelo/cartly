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
            $"/shopping-lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { quantity = 3m, clearNote = true })
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.Name.ShouldBe("Milk");
        item.Note.ShouldBeNull();
        item.Quantity.ShouldBe(3m);
        item.LineTotal.ShouldBe(13.50m);
    }

    [Fact]
    public async Task ChecksAndUnchecksAnItem()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });
        var itemId = list.Items[0].Id;

        var checkedList = await CheckAsync(session, list.Id, itemId);
        checkedList.Items[0].IsChecked.ShouldBeTrue();
        checkedList.Items[0].CheckedBy.ShouldBe(me.Id.Value);
        // Absolute, so sending it again changes nothing.
        (await CheckAsync(session, list.Id, itemId))
            .Items[0]
            .IsChecked.ShouldBeTrue();

        var uncheckedList = await CheckAsync(session, list.Id, itemId, isChecked: false);
        uncheckedList.Items[0].IsChecked.ShouldBeFalse();
        uncheckedList.Items[0].CheckedBy.ShouldBeNull();
    }

    [Fact]
    public async Task ChangesFieldsAndChecksTogether()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });

        var changed = await session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/shopping-lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { priceAmount = 4.50m, @checked = true })
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.PriceAmount.ShouldBe(4.50m);
        item.IsChecked.ShouldBeTrue();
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
                session.Client.PatchAsync(
                    $"/shopping-lists/{list.Id}/items/{item.Id}",
                    Body(new { @checked = true }),
                    TestContext.Current.CancellationToken
                )
            )
        );

        responses.ShouldAllBe(response => response.IsSuccessStatusCode);
        (await GetAsync(session, list.Id)).Items.ShouldAllBe(item => item.IsChecked);
    }

    [Fact]
    public async Task ReturnsNotFoundForAnUnknownItem()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        await session.Client.PatchAndEnsureNotFoundAsync(
            $"/shopping-lists/{list.Id}/items/{Guid.CreateVersion7()}",
            Body(new { @checked = true })
        );
    }

    [Fact]
    public async Task NamesTheQuantityWhenItDoesntFitTheItemsUnit()
    {
        // Only the use case knows the item's unit, so the domain refuses this and the use case
        // names the field.
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Eggs", quantity = 12m });

        var response = await session.Client.PatchAsync(
            $"/shopping-lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { quantity = 1.5m }),
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe(["quantity"]);
    }
}
