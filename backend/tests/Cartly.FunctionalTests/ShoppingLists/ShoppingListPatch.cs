using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListPatch(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task ChangesOnlyTheFieldsSent()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(
            session,
            extra: new
            {
                name = "Weekly",
                store = "Market",
                currency = "BRL",
            }
        );

        var changed = await session.Client.PatchAndDeserializeAsync<ShoppingListRecord>(
            $"/shopping-lists/{list.Id}",
            Body(new { name = "Party" })
        );

        changed.Name.ShouldBe("Party");
        changed.Store.ShouldBe("Market");
        changed.Version.ShouldNotBe(list.Version);
    }

    [Fact]
    public async Task AppliesTheChangeGivenTheCurrentETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var response = await session.Client.SendAsync(
            WithIfMatch(
                HttpMethod.Patch,
                $"/shopping-lists/{list.Id}",
                $"\"{list.Version}\"",
                new { name = "New" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ReturnsPreconditionFailedGivenAStaleETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Milk" });

        var response = await session.Client.SendAsync(
            WithIfMatch(
                HttpMethod.Patch,
                $"/shopping-lists/{list.Id}",
                $"\"{list.Version}\"",
                new { name = "New" }
            ),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        (await GetAsync(session, list.Id)).Name.ShouldBe("Groceries");
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await stranger.Client.PatchAsync(
            $"/shopping-lists/{list.Id}",
            Body(new { name = "Mine now" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task AnswersOnlyOkOrConflictWhenWritesRaceWithoutIfMatch()
    {
        // Without If-Match there's no precondition, so a write that loses the race is a 409,
        // never a 412 (and never a 500).
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);

        var responses = await Task.WhenAll(
            Enumerable
                .Range(1, 6)
                .Select(i =>
                    session.Client.PatchAsync(
                        $"/shopping-lists/{list.Id}",
                        Body(new { name = $"Name {i}" }),
                        TestContext.Current.CancellationToken
                    )
                )
        );

        responses.ShouldAllBe(response =>
            response.StatusCode == HttpStatusCode.OK
            || response.StatusCode == HttpStatusCode.Conflict
        );
        responses.ShouldContain(response => response.StatusCode == HttpStatusCode.OK);
    }
}
