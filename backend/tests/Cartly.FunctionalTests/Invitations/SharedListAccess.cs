using Cartly.Web.Endpoints.ShoppingLists;
using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.Invitations;

/// <summary>The authorization matrix of a shared list (ADR 021).</summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class SharedListAccess(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task LetsAnEditorChangeItemsButNotTheList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, editorUser, editor) = await SharedAsync(factory, owner, "Editor");
        var list = await GetAsync(editor, listId);

        var checkedList = await CheckAsync(editor, listId, list.Items[1].Id);
        checkedList.Items[1].CheckedBy.ShouldBe(editorUser.Id.Value);
        await AddItemAsync(editor, listId, new { name = "Juice" });

        (
            await editor.Client.PatchAsync(
                $"/lists/{listId}",
                Body(new { name = "Mine" }),
                TestContext.Current.CancellationToken
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await editor.Client.DeleteAndEnsureForbiddenAsync($"/lists/{listId}");
    }

    [Fact]
    public async Task LetsAViewerReadButNotChange()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, viewer) = await SharedAsync(factory, owner, "Viewer");
        var list = await GetAsync(viewer, listId);

        list.YourRole.ShouldBe("Viewer");
        list.People.Select(person => person.Role).ShouldBe(["Owner", "Viewer"]);
        await viewer.Client.PostAndEnsureForbiddenAsync(
            $"/lists/{listId}/items/{list.Items[0].Id}/check",
            null
        );
        // Shopping it again makes the viewer's own copy.
        var copy = await viewer.Client.PostAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{listId}/duplicate",
            null
        );
        copy.YourRole.ShouldBe("Owner");
    }

    [Fact]
    public async Task ListsSharedListsWithTheirOwner()
    {
        var (owner, ownerSession) = await factory.CreateSignedInSessionAsync();
        var (listId, _, member) = await SharedAsync(factory, ownerSession, "Editor");
        await CreateAsync(member, "My own");

        var shared = await member.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/lists?ownership=shared"
        );
        var mine = await member.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/lists?ownership=mine"
        );

        var summary = shared.Items.ShouldHaveSingleItem();
        summary.Id.ShouldBe(listId);
        summary.YourRole.ShouldBe("Editor");
        summary.OwnerName.ShouldBe(owner.Name.Value);
        mine.Items.ShouldHaveSingleItem().Name.ShouldBe("My own");
    }

    [Fact]
    public async Task CutsARemovedMemberOffAtOnce()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, member, memberSession) = await SharedAsync(factory, owner, "Editor");

        await owner.Client.DeleteAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{listId}/members/{member.Id.Value}"
        );

        await memberSession.Client.GetAndEnsureNotFoundAsync($"/lists/{listId}");
    }

    [Fact]
    public async Task LetsAMemberLeave()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, memberSession) = await SharedAsync(factory, owner, "Viewer");

        (
            await memberSession.Client.PostAsync(
                $"/lists/{listId}/leave",
                null,
                TestContext.Current.CancellationToken
            )
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await memberSession.Client.GetAndEnsureNotFoundAsync($"/lists/{listId}");
        (await GetAsync(owner, listId)).People.ShouldHaveSingleItem().Role.ShouldBe("Owner");
    }

    [Fact]
    public async Task ChangesAMembersRole()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, member, memberSession) = await SharedAsync(factory, owner, "Viewer");

        await owner.Client.PutAndDeserializeAsync<ShoppingListRecord>(
            $"/lists/{listId}/members/{member.Id.Value}",
            Body(new { role = "Editor" })
        );

        (await GetAsync(memberSession, listId)).YourRole.ShouldBe("Editor");
    }

    [Fact]
    public async Task KeepsTheOwnerFromLeaving()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await owner.Client.PostAsync(
            $"/lists/{list.Id}/leave",
            null,
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}
