using Cartly.Web.Endpoints.Invitations.PreviewInvitation;
using Cartly.Web.Endpoints.ShoppingLists.AddMember;
using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.Invitations;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class ShoppingListMembersPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task PreviewsAndJoinsTheListAsAMember()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner, "Party");
        var invitation = await InviteAsync(owner, list.Id, new { });
        var (_, guest) = await factory.CreateSignedInSessionAsync();

        var preview = await guest.Client.PostAndDeserializeAsync<InvitationPreviewResponse>(
            "/invitations/preview",
            Body(new { token = invitation.Token })
        );
        var response = await AcceptAsync(guest, preview.ListId, invitation.Token);
        var member = await response.Content.ReadFromJsonAsync<AddMemberResponse>(
            TestContext.Current.CancellationToken
        );

        preview.ListId.ShouldBe(list.Id);
        preview.ListName.ShouldBe("Party");
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        member!.ListId.ShouldBe(list.Id);
        member.Role.ShouldBe("Member");
        response
            .Headers.Location!.ToString()
            .ShouldBe($"/shopping-lists/{list.Id}/members/{member.UserId}");
        (await GetAsync(guest, list.Id))
            .Members.ShouldHaveSingleItem()
            .UserId.ShouldBe(member.UserId);
    }

    [Fact]
    public async Task IsIdempotentForSomeoneAlreadyOnTheList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, memberSession) = await SharedAsync(factory, owner);
        var secondInvitation = await InviteAsync(owner, listId, new { });

        (
            await AcceptAsync(memberSession, listId, secondInvitation.Token)
        ).EnsureSuccessStatusCode();

        (await GetAsync(memberSession, listId)).Members.ShouldHaveSingleItem();
        // Not used up: the invitation is still there for someone else.
        var (_, other) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(other, listId, secondInvitation.Token)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task UsesASingleUseInvitationOnce()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { });
        var (_, first) = await factory.CreateSignedInSessionAsync();
        var (_, second) = await factory.CreateSignedInSessionAsync();

        (await AcceptAsync(first, list.Id, invitation.Token)).EnsureSuccessStatusCode();

        (await AcceptAsync(second, list.Id, invitation.Token)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
    }

    [Fact]
    public async Task LetsOnlyOneOfTwoRacingPeopleUseASingleUseInvitation()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { });
        var (_, first) = await factory.CreateSignedInSessionAsync();
        var (_, second) = await factory.CreateSignedInSessionAsync();

        var responses = await Task.WhenAll(
            AcceptAsync(first, list.Id, invitation.Token),
            AcceptAsync(second, list.Id, invitation.Token)
        );

        // The loser either lost the race to save (409) or read the invitation already used (404).
        responses.Count(response => response.IsSuccessStatusCode).ShouldBe(1);
        responses
            .Single(response => !response.IsSuccessStatusCode)
            .StatusCode.ShouldBeOneOf(HttpStatusCode.Conflict, HttpStatusCode.NotFound);
        (await GetAsync(owner, list.Id)).Members.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task RefusesAnEmailInvitationForAnotherAddress()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(
            owner,
            list.Id,
            new { email = $"bea-{Guid.NewGuid():N}@example.com" }
        );
        var (_, eve) = await factory.CreateSignedInSessionAsync();

        (await AcceptAsync(eve, list.Id, invitation.Token)).StatusCode.ShouldBe(
            HttpStatusCode.Forbidden
        );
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
            new { email = email.ToUpperInvariant() }
        );
        var (_, bea) = await SignedInAsAsync(factory, email);

        (await AcceptAsync(bea, list.Id, invitation.Token)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task ReturnsNotFoundOnceExpired()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { expiresInDays = 1 });
        var (_, guest) = await factory.CreateSignedInSessionAsync();
        factory.Time.Advance(TimeSpan.FromDays(2));

        (await AcceptAsync(guest, list.Id, invitation.Token)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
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

    [Fact]
    public async Task ReturnsNotFoundForAnotherListsInvitation()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var invited = await CreateAsync(owner, "Invited");
        var other = await CreateAsync(owner, "Other");
        var invitation = await InviteAsync(owner, invited.Id, new { });
        var (_, guest) = await factory.CreateSignedInSessionAsync();

        (await AcceptAsync(guest, other.Id, invitation.Token)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
        await guest.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{other.Id}");
        // Not used: it still works on its own list.
        (await AcceptAsync(guest, invited.Id, invitation.Token)).EnsureSuccessStatusCode();
    }
}
