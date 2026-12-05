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

        created.EmailSent.ShouldBeTrue();
        created.Invitation.MaxUses.ShouldBe(1);
        var sent = factory.EmailSender.Sent.Last(message => message.To == email);
        sent.Subject.ShouldContain("Party");
        sent.Body.ShouldContain($"{CustomWebApplicationFactory<Program>.ClientUrl}/invite#t=");
        sent.Body.ShouldContain(created.Token);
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

            created.EmailSent.ShouldBeFalse();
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
            .ShouldBe(
                Cartly.Core.Aggregates.ListInvitationAggregate.Errors.ListInvitationErrors.NotFound.Errors.Single()
            );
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
