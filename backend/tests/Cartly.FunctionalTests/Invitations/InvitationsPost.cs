using Cartly.UseCases.ShoppingLists;
using Cartly.Web.Endpoints.Invitations;
using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.Invitations;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class InvitationsPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task EmailsAnInvitationLinkWithTheTokenInTheFragment()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner, "Party");
        var email = $"bea-{Guid.NewGuid():N}@example.com";

        var created = await InviteAsync(owner, list.Id, new { email });

        created.Invitation.MaxUses.ShouldBe(1);
        var sent = factory.EmailSender.Sent.Last(message => message.To == email);
        sent.Subject.ShouldContain("Party");
        sent.Body.ShouldContain($"{CustomWebApplicationFactory<Program>.ClientUrl}/invite#t=");
        sent.Body.ShouldContain(created.Token);
    }

    [Fact]
    public async Task KeepsTheInviteesEmailAsTypedAndAcceptsItInAnyCase()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var bea = await factory.CreateUserAsync();
        var email = $"{bea.Email.LocalPart.ToUpperInvariant()}@{bea.Email.Domain}";

        var created = await InviteAsync(owner, list.Id, new { email });

        var open = await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
            $"/shopping-lists/{list.Id}/invitations"
        );
        open.ShouldHaveSingleItem().InviteeEmail.ShouldBe(email);
        var session = new TestSession(factory);
        (await session.LoginAsync(bea.Email.Address)).EnsureSuccessStatusCode();
        (await AcceptAsync(session, list.Id, created.Token)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task RefusesAGuestsEmailInvitationWithoutSendingIt()
    {
        var guest = new TestSession(factory);
        (await guest.SignInAsGuestAsync()).EnsureSuccessStatusCode();
        var list = await CreateAsync(guest);
        var email = $"bea-{Guid.NewGuid():N}@example.com";

        var response = await guest.Client.PostAsJsonAsync(
            $"/shopping-lists/{list.Id}/invitations",
            new { email },
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ProblemDetail.OfAsync(response)).ShouldBe(
            ShoppingListErrors.EmailInviteNotAllowed.Description
        );
        factory.EmailSender.Sent.ShouldNotContain(message => message.To == email);
    }

    [Fact]
    public async Task LetsAGuestCreateAnInviteLink()
    {
        var guest = new TestSession(factory);
        (await guest.SignInAsGuestAsync()).EnsureSuccessStatusCode();
        var list = await CreateAsync(guest);

        var created = await InviteAsync(guest, list.Id, new { });

        created.Token.ShouldNotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("bea@localhost")]
    [InlineData("bea..b@example.com")]
    public async Task RefusesAMalformedEmail(string email)
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await owner.Client.PostAsJsonAsync(
            $"/shopping-lists/{list.Id}/invitations",
            new { email },
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task StillReturnsTheLinkWhenTheEmailFails()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        factory.EmailSender.FailWith = new InvalidOperationException("SMTP down");
        try
        {
            var created = await InviteAsync(owner, list.Id, new { email = "nobody@example.com" });

            created.Token.ShouldNotBeNullOrEmpty();
        }
        finally
        {
            factory.EmailSender.FailWith = null;
        }
    }

    [Fact]
    public async Task ListsOpenInvitationsWithoutTokensAndRevokesThem()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var created = await InviteAsync(owner, list.Id, new { maxUses = 3 });

        var open = await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
            $"/shopping-lists/{list.Id}/invitations"
        );
        open.ShouldHaveSingleItem().MaxUses.ShouldBe(3);
        await owner.Client.DeleteAndEnsureNoContentAsync(
            $"/shopping-lists/{list.Id}/invitations/{created.Invitation.Id}"
        );

        (
            await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
                $"/shopping-lists/{list.Id}/invitations"
            )
        ).ShouldBeEmpty();
        var (_, someone) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(someone, list.Id, created.Token)).StatusCode.ShouldBe(
            HttpStatusCode.NotFound
        );
    }

    [Fact]
    public async Task SaysAnInvitationThatIsGoneNoLongerExists()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var again = await owner.Client.DeleteAsync(
            $"/shopping-lists/{list.Id}/invitations/{Guid.CreateVersion7()}",
            TestContext.Current.CancellationToken
        );

        again.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await again.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(
            TestContext.Current.CancellationToken
        );
        problem
            .GetProperty("detail")
            .GetString()
            .ShouldBe(Cartly.UseCases.Invitations.InvitationErrors.NotFound.Description);
    }

    [Fact]
    public async Task ReturnsNotFoundWhenRevokingAnotherListsInvitation()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);
        var other = await CreateAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { });

        await owner.Client.DeleteAndEnsureNotFoundAsync(
            $"/shopping-lists/{other.Id}/invitations/{invitation.Invitation.Id}"
        );

        (
            await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
                $"/shopping-lists/{list.Id}/invitations"
            )
        ).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ChangesTheListsVersion()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await InviteAsync(owner, list.Id, new { });

        (await GetAsync(owner, list.Id)).Version.ShouldBe(list.Version + 1);
    }

    [Fact]
    public async Task ReturnsForbiddenForAMember()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, member) = await SharedAsync(factory, owner);

        await member.Client.PostAndEnsureForbiddenAsync(
            $"/shopping-lists/{listId}/invitations",
            Body(new { })
        );
    }
}
