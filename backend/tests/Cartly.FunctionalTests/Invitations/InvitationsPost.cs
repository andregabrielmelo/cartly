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

        var created = await InviteAsync(owner, list.Id, new { role = "Editor", email });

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
            var created = await InviteAsync(
                owner,
                list.Id,
                new { role = "Viewer", email = "nobody@example.com" }
            );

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
        var created = await InviteAsync(owner, list.Id, new { role = "Viewer", maxUses = 3 });

        var open = await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
            $"/lists/{list.Id}/invitations"
        );
        open.ShouldHaveSingleItem().MaxUses.ShouldBe(3);
        await owner.Client.DeleteAndEnsureNoContentAsync(
            $"/lists/{list.Id}/invitations/{created.Invitation.Id}"
        );

        (
            await owner.Client.GetAndDeserializeAsync<List<InvitationRecord>>(
                $"/lists/{list.Id}/invitations"
            )
        ).ShouldBeEmpty();
        var (_, someone) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(someone, created.Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ReturnsForbiddenForAnEditor()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, editor) = await SharedAsync(factory, owner, "Editor");

        await editor.Client.PostAndEnsureForbiddenAsync(
            $"/lists/{listId}/invitations",
            Body(new { role = "Viewer" })
        );
    }

    [Fact]
    public async Task ReturnsBadRequestForTheOwnerRole()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        await owner.Client.PostAndEnsureBadRequestAsync(
            $"/lists/{list.Id}/invitations",
            Body(new { role = "Owner" })
        );
    }
}
