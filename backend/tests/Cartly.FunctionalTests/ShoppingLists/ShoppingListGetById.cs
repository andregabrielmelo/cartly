using Cartly.FunctionalTests.Invitations;
using Cartly.Web.Endpoints.Users;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListGetById(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ReturnsTheListWithItsItemsTotalsAndETag()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();
        var created = await WithCheckedItemAsync(session);

        var response = await session.Client.GetAsync(
            $"/shopping-lists/{created.Id}",
            TestContext.Current.CancellationToken
        );

        response.EnsureSuccessStatusCode();
        response.Headers.ETag!.Tag.ShouldBe($"\"{created.Version}\"");
        var list = await GetAsync(session, created.Id);
        list.Items.Select(item => item.Name).ShouldBe(["Milk", "Eggs"]);
        list.Totals.Total.ShouldBe(16.50m);
        list.Totals.CartTotal.ShouldBe(4.50m);
        list.Owner.ShouldBeNull(); // only when expanded
        list.Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task NamesTheOwnerWithoutTheirPhoneNumber()
    {
        var (me, session) = await factory.CreateSignedInSessionAsync();
        (
            await session.Client.PutAsync(
                $"/users/{me.Id.Value}",
                Body(
                    new
                    {
                        name = me.Name.Value,
                        phoneNumber = "11 98765 4321",
                        phoneCountryCode = "+55",
                    }
                ),
                TestContext.Current.CancellationToken
            )
        ).EnsureSuccessStatusCode();
        var created = await CreateAsync(session);

        var json = await session.Client.GetStringAsync(
            $"/shopping-lists/{created.Id}?expand=owner",
            TestContext.Current.CancellationToken
        );
        var list = await GetAsync(session, created.Id, "owner");

        // The people on a list don't see each other's phone numbers.
        list.Owner.ShouldBe(new UserRecord(me.Id.Value, me.Name.Value, null));
        json.ShouldNotContain("98765");
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await stranger.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{list.Id}");
    }

    [Fact]
    public async Task ReturnsNotFoundForAnUnknownList()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{Guid.CreateVersion7()}");
    }

    [Fact]
    public async Task SaysTheListDoesNotExistOrIsNotShared()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await stranger.Client.GetAsync(
            $"/shopping-lists/{list.Id}",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(
            TestContext.Current.CancellationToken
        );
        problem
            .GetProperty("detail")
            .GetString()
            .ShouldBe(Cartly.UseCases.ShoppingLists.ShoppingListErrors.NotFound.Errors.Single());
    }

    [Fact]
    public async Task ExpandsTheOwnerAndTheMembersUsers()
    {
        var (owner, session) = await factory.CreateSignedInSessionAsync();
        var (listId, memberUser, _) = await SharingApi.SharedAsync(factory, session);

        var list = await GetAsync(session, listId, "Owner, MEMBERS");

        list.Owner.ShouldBe(new UserRecord(owner.Id.Value, owner.Name.Value, null));
        list.Members.ShouldHaveSingleItem()
            .User.ShouldBe(new UserRecord(memberUser.Id.Value, memberUser.Name.Value, null));
    }

    [Fact]
    public async Task ExpandsOnlyWhatItIsAskedFor()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var (listId, _, _) = await SharingApi.SharedAsync(factory, session);

        var list = await GetAsync(session, listId, "members");

        list.Owner.ShouldBeNull();
        list.Members.ShouldHaveSingleItem().User.ShouldNotBeNull();
    }

    [Fact]
    public async Task ReturnsOnlyTheRequestedFieldsAndTheId()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var created = await WithCheckedItemAsync(session);

        var response = await session.Client.GetAsync(
            $"/shopping-lists/{created.Id}?fields=name,TOTALS",
            TestContext.Current.CancellationToken
        );

        response.EnsureSuccessStatusCode();
        response.Headers.ETag!.Tag.ShouldBe($"\"{created.Version}\"");
        var body = await Json(response);
        PropertyNames(body).ShouldBe(["id", "name", "totals"], ignoreOrder: true);
        body.GetProperty("id").GetGuid().ShouldBe(created.Id);
        // An object property comes back whole.
        body.GetProperty("totals").GetProperty("total").GetDecimal().ShouldBe(16.50m);
    }

    [Fact]
    public async Task KeepsAnExpandedRelationThatFieldsLeavesOut()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var created = await CreateAsync(session);

        var response = await session.Client.GetAsync(
            $"/shopping-lists/{created.Id}?fields=name&expand=owner",
            TestContext.Current.CancellationToken
        );

        var body = await Json(response);
        PropertyNames(body).ShouldBe(["id", "name", "owner"], ignoreOrder: true);
        body.GetProperty("owner").GetProperty("name").GetString().ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("fields=price", "fields")]
    [InlineData("fields=items.name", "fields")]
    [InlineData("fields=name,", "fields")]
    [InlineData("expand=items", "expand")]
    [InlineData("expand=owner.name", "expand")]
    [InlineData("expand=1", "expand")]
    [InlineData("expand=none", "expand")]
    public async Task ReturnsBadRequestGivenAnUnknownFieldOrExpansion(string query, string field)
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var response = await session.Client.GetAsync(
            $"/shopping-lists/{list.Id}?{query}",
            TestContext.Current.CancellationToken
        );

        (await ErrorFields.OfAsync(response)).ShouldBe([field]);
    }

    private static async Task<System.Text.Json.JsonElement> Json(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(
            TestContext.Current.CancellationToken
        );
    }

    private static IEnumerable<string> PropertyNames(System.Text.Json.JsonElement body) =>
        body.EnumerateObject().Select(property => property.Name);
}
