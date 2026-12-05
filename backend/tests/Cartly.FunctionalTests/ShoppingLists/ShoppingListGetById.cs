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
        list.Owner.ShouldBe(new UserRecord(me.Id.Value, me.Name.Value, null));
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
            $"/shopping-lists/{created.Id}",
            TestContext.Current.CancellationToken
        );
        var list = await GetAsync(session, created.Id);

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
            .ShouldBe(
                Cartly.Core.Aggregates.ShoppingListAggregate.Errors.ShoppingListErrors.NotFound.Errors.Single()
            );
    }
}
