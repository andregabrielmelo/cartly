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
                unitPrice = 4.50m,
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
        (await CheckAsync(session, list.Id, itemId)).Items[0].IsChecked.ShouldBeTrue();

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
            Body(new { unitPrice = 4.50m, @checked = true })
        );

        var item = changed.Items.ShouldHaveSingleItem();
        item.UnitPrice.ShouldBe(4.50m);
        item.IsChecked.ShouldBeTrue();
    }

    [Fact]
    public async Task ChecksTwoItemsAtTheSameTimeWithoutLosingAnUpdate()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Milk" });
        list = await AddItemAsync(session, list.Id, new { name = "Bread" });

        // Both writes may load the same version; the one that saves second loses the race and is
        // answered 409, never saved over the other (nothing retries it).
        var responses = await Task.WhenAll(
            list.Items.Select(item =>
                session.Client.PatchAsync(
                    $"/shopping-lists/{list.Id}/items/{item.Id}",
                    Body(new { @checked = true }),
                    TestContext.Current.CancellationToken
                )
            )
        );

        responses.ShouldAllBe(response =>
            response.StatusCode == HttpStatusCode.OK
            || response.StatusCode == HttpStatusCode.Conflict
        );
        responses.ShouldContain(response => response.StatusCode == HttpStatusCode.OK);
        var saved = await GetAsync(session, list.Id);
        for (var i = 0; i < list.Items.Count; i++)
        {
            // Every write that was answered 200 is saved; one answered 409 changed nothing.
            saved
                .Items.Single(item => item.Id == list.Items[i].Id)
                .IsChecked.ShouldBe(responses[i].StatusCode == HttpStatusCode.OK);
        }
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
    public async Task RefusesAQuantityThatDoesntFitTheItemsUnit()
    {
        // Only the use case knows the item's unit, so the domain refuses this, not the validator.
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        list = await AddItemAsync(session, list.Id, new { name = "Eggs", quantity = 12m });

        var response = await session.Client.PatchAsync(
            $"/shopping-lists/{list.Id}/items/{list.Items[0].Id}",
            Body(new { quantity = 1.5m }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetail.OfAsync(response)).ShouldBe(
            "A quantity in Piece must be a whole number."
        );
    }
}
