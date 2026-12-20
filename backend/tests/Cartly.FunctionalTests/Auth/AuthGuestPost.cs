using Cartly.UseCases.Constants;
using Cartly.Web.Endpoints.ShoppingLists.List;
using static Cartly.FunctionalTests.User.UserMe;

namespace Cartly.FunctionalTests.Auth;

/// <summary><c>POST /auth/guest</c>: "Try it as a guest" (ADR 048).</summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthGuestPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task SignsInANewGuestWhoseAccountExpiresInADay()
    {
        var session = new TestSession(factory);

        var response = await session.SignInAsGuestAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        session.SessionCookie.ShouldNotBeNull();
        var me = await session.Client.GetAndDeserializeAsync<MeBody>("/users/me");
        me.Name.ShouldBe("Guest");
        me.Permissions.ShouldBeEmpty();
        me.GuestExpiresAt.ShouldNotBeNull()
            .ShouldBe(factory.Time.GetUtcNow() + GuestConstants.Lifetime, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task GivesTheGuestAListOfTheirOwnAndOneSharedWithThem()
    {
        var session = new TestSession(factory);
        (await session.SignInAsGuestAsync()).EnsureSuccessStatusCode();

        var page = await session.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/shopping-lists"
        );

        page.Items.Select(list => list.YourRole).Order().ShouldBe(["Member", "Owner"]);
        var own = page.Items.Single(list => list.YourRole == "Owner");
        own.Total.ShouldBe(156.26m);
        own.CartTotal.ShouldBe(41.06m);
        page.Items.Single(list => list.YourRole == "Member").OwnerName.ShouldBe("Maria Souza");
    }

    [Fact]
    public async Task MakesADifferentGuestEachTime()
    {
        var first = new TestSession(factory);
        var second = new TestSession(factory);
        (await first.SignInAsGuestAsync()).EnsureSuccessStatusCode();
        (await second.SignInAsGuestAsync()).EnsureSuccessStatusCode();

        var firstMe = await first.Client.GetAndDeserializeAsync<MeBody>("/users/me");
        var secondMe = await second.Client.GetAndDeserializeAsync<MeBody>("/users/me");

        firstMe.Id.ShouldNotBe(secondMe.Id);
    }
}
