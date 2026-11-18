using Cartly.Web.Endpoints.Invitations;
using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.Invitations;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class InvitationAcceptPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task PreviewsAndJoinsTheListWithTheInvitationsRole()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner, "Party");
        var invitation = await InviteAsync(owner, list.Id, new { role = "Editor" });
        var (_, guest) = await factory.CreateSignedInSessionAsync();

        var preview = await guest.Client.PostAndDeserializeAsync<InvitationPreviewResponse>(
            "/invitations/preview",
            Body(new { token = invitation.Token })
        );
        var accepted = await guest.Client.PostAndDeserializeAsync<AcceptInvitationResponse>(
            "/invitations/accept",
            Body(new { token = invitation.Token })
        );

        preview.ListName.ShouldBe("Party");
        preview.Role.ShouldBe("Editor");
        accepted.ListId.ShouldBe(list.Id);
        (await GetAsync(guest, list.Id)).YourRole.ShouldBe("Editor");
    }

    [Fact]
    public async Task IsIdempotentAndKeepsTheMembersRole()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, viewer) = await SharedAsync(factory, owner, "Viewer");
        var editorInvitation = await InviteAsync(owner, listId, new { role = "Editor" });

        (await AcceptAsync(viewer, editorInvitation.Token)).EnsureSuccessStatusCode();

        (await GetAsync(viewer, listId)).YourRole.ShouldBe("Viewer");
        // Not used up: the invitation is still there for someone else.
        var (_, other) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(other, editorInvitation.Token)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task UsesASingleUseInvitationOnce()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { role = "Viewer" });
        var (_, first) = await factory.CreateSignedInSessionAsync();
        var (_, second) = await factory.CreateSignedInSessionAsync();

        (await AcceptAsync(first, invitation.Token)).EnsureSuccessStatusCode();

        (await AcceptAsync(second, invitation.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task LetsOnlyOneOfTwoRacingPeopleUseASingleUseInvitation()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { role = "Viewer" });
        var (_, first) = await factory.CreateSignedInSessionAsync();
        var (_, second) = await factory.CreateSignedInSessionAsync();

        var responses = await Task.WhenAll(
            AcceptAsync(first, invitation.Token),
            AcceptAsync(second, invitation.Token)
        );

        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.NotFound).ShouldBe(1);
    }

    [Fact]
    public async Task RefusesAnEmailInvitationForAnotherAddress()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(
            owner,
            list.Id,
            new { role = "Editor", email = $"bea-{Guid.NewGuid():N}@example.com" }
        );
        var (_, eve) = await factory.CreateSignedInSessionAsync();

        (await AcceptAsync(eve, invitation.Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AcceptsAnEmailInvitationForTheInviteesAddressInAnyCase()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var email = $"bea-{Guid.NewGuid():N}@example.com";
        var invitation = await InviteAsync(
            owner,
            list.Id,
            new { role = "Editor", email = email.ToUpperInvariant() }
        );
        var (_, bea) = await SignedInAsAsync(factory, email);

        (await AcceptAsync(bea, invitation.Token)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ReturnsNotFoundOnceExpired()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(
            owner,
            list.Id,
            new { role = "Viewer", expiresInDays = 1 }
        );
        var (_, guest) = await factory.CreateSignedInSessionAsync();
        factory.Time.Advance(TimeSpan.FromDays(2));

        (await AcceptAsync(guest, invitation.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReturnsTheSameNotFoundForAnUnknownToken()
    {
        var (_, guest) = await factory.CreateSignedInSessionAsync();

        var response = await guest.Client.PostAsync(
            "/invitations/preview",
            Body(new { token = "not-a-real-token" }),
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
