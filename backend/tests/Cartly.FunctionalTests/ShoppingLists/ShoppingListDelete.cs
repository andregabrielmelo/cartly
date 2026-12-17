using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.ShoppingLists;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListDelete(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task DeletesTheListAndItsItems()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await WithCheckedItemAsync(session);

        await session.Client.DeleteAndEnsureNoContentAsync($"/shopping-lists/{list.Id}");

        await session.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{list.Id}");
    }

    [Fact]
    public async Task DeletesItsInvitationsAndNoOthers()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var other = await CreateAsync(owner);
        var email = $"bea-{Guid.NewGuid():N}@example.com";
        var deleted = await InviteAsync(owner, list.Id, new { email });
        var kept = await InviteAsync(owner, other.Id, new { });

        await owner.Client.DeleteAndEnsureNoContentAsync($"/shopping-lists/{list.Id}");

        (await InvitationExistsAsync(factory, deleted.Invitation.Id)).ShouldBeFalse();
        (await InvitationExistsAsync(factory, kept.Invitation.Id)).ShouldBeTrue();
    }

    [Fact]
    public async Task ReturnsNotFoundForSomeoneElsesList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (_, stranger) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await stranger.Client.DeleteAndEnsureNotFoundAsync($"/shopping-lists/{list.Id}");
        await GetAsync(owner, list.Id);
    }

    [Fact]
    public async Task ReturnsPreconditionFailedGivenAStaleETag()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(session);
        await AddItemAsync(session, list.Id, new { name = "Milk" });

        var response = await session.Client.SendAsync(
            WithIfMatch(HttpMethod.Delete, $"/shopping-lists/{list.Id}", $"\"{list.Version}\""),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}
