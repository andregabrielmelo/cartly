using Cartly.Web.Endpoints.ShoppingLists;
using Cartly.Web.Endpoints.ShoppingLists.ListShoppingLists;
using static Cartly.FunctionalTests.Invitations.SharingApi;
using static Cartly.FunctionalTests.ShoppingLists.ShoppingListApi;

namespace Cartly.FunctionalTests.Invitations;

/// <summary>The authorization matrix of a shared list (ADR 021).</summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class SharedListAccess(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task LetsAMemberChangeItemsButNotTheList()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, memberUser, member) = await SharedAsync(factory, owner);
        var list = await GetAsync(member, listId, "owner,members");

        // Reading the list with its users expanded names the owner and the members.
        list.OwnerId.ShouldNotBe(memberUser.Id.Value);
        list.Owner.ShouldNotBeNull().Id.ShouldBe(list.OwnerId);
        var shared = list.Members.ShouldHaveSingleItem();
        shared.UserId.ShouldBe(memberUser.Id.Value);
        shared.User.ShouldNotBeNull().Name.ShouldBe(memberUser.Name.Value);

        var checkedList = await CheckAsync(member, listId, list.Items[1].Id);
        checkedList.Items[1].CheckedBy.ShouldBe(memberUser.Id.Value);
        // A write's response has the members, but not their names.
        checkedList.Owner.ShouldBeNull();
        checkedList.Members.ShouldHaveSingleItem().User.ShouldBeNull();
        await AddItemAsync(member, listId, new { name = "Juice" });

        (
            await member.Client.PatchAsync(
                $"/shopping-lists/{listId}",
                Body(new { name = "Mine" }),
                TestContext.Current.CancellationToken
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await member.Client.DeleteAndEnsureForbiddenAsync($"/shopping-lists/{listId}");
    }

    [Fact]
    public async Task ListsSharedListsNextToTheirOwnWithTheirOwner()
    {
        var (owner, ownerSession) = await factory.CreateSignedInSessionAsync();
        var (listId, _, member) = await SharedAsync(factory, ownerSession);
        await CreateAsync(member, "My own");

        var page = await member.Client.GetAndDeserializeAsync<ShoppingListListResponse>(
            "/shopping-lists"
        );

        page.Items.Select(list => list.Name).ShouldBe(["My own", "Groceries"], ignoreOrder: true);
        var shared = page.Items.Single(list => list.Id == listId);
        shared.YourRole.ShouldBe("Member");
        shared.OwnerName.ShouldBe(owner.Name.Value);
        page.Items.Single(list => list.Name == "My own").YourRole.ShouldBe("Owner");
    }

    [Fact]
    public async Task CutsARemovedMemberOffAtOnce()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, member, memberSession) = await SharedAsync(factory, owner);

        await owner.Client.DeleteAndDeserializeAsync<ShoppingListRecord>(
            $"/shopping-lists/{listId}/members/{member.Id.Value}"
        );

        await memberSession.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{listId}");
    }

    [Fact]
    public async Task LetsAMemberLeave()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var (listId, _, memberSession) = await SharedAsync(factory, owner);

        await memberSession.Client.DeleteAndEnsureNoContentAsync(
            $"/shopping-lists/{listId}/members/me"
        );

        await memberSession.Client.GetAndEnsureNotFoundAsync($"/shopping-lists/{listId}");
        (await GetAsync(owner, listId)).Members.ShouldBeEmpty();
    }

    [Fact]
    public async Task KeepsTheOwnerFromLeaving()
    {
        var (_, owner) = await factory.CreateSignedInSessionAsync();
        var list = await CreateAsync(owner);

        var response = await owner.Client.DeleteAsync(
            $"/shopping-lists/{list.Id}/members/me",
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}
