using Cartly.FunctionalTests.ShoppingLists;
using Cartly.Web.Endpoints.Invitations.CreateInvitation;

namespace Cartly.FunctionalTests.Invitations;

/// <summary>Invitations and shared lists, for the tests.</summary>
public static class SharingApi
{
    public static Task<CreatedInvitationResponse> InviteAsync(
        TestSession owner,
        Guid listId,
        object invitation
    ) =>
        owner.Client.PostAndDeserializeAsync<CreatedInvitationResponse>(
            $"/shopping-lists/{listId}/invitations",
            ShoppingListApi.Body(invitation)
        );

    /// <summary>Accepts an invitation: joins the list, which creates the caller's membership.</summary>
    public static Task<HttpResponseMessage> AcceptAsync(
        TestSession session,
        Guid listId,
        string token
    ) =>
        session.Client.PostAsync(
            $"/shopping-lists/{listId}/members",
            ShoppingListApi.Body(new { invitationToken = token }),
            TestContext.Current.CancellationToken
        );

    /// <summary>A list owned by <c>owner</c>, shared with a new member.</summary>
    public static async Task<(Guid ListId, TestUser Member, TestSession MemberSession)> SharedAsync(
        CustomWebApplicationFactory<Program> factory,
        TestSession owner
    )
    {
        var list = await ShoppingListApi.WithCheckedItemAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { });
        var (member, session) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(session, list.Id, invitation.Token)).EnsureSuccessStatusCode();
        return (list.Id, member, session);
    }

    /// <summary>A signed-in session for an account with <paramref name="email"/>.</summary>
    public static async Task<(TestUser User, TestSession Session)> SignedInAsAsync(
        CustomWebApplicationFactory<Program> factory,
        string email
    )
    {
        var user = await factory.CreateUserAsync(email: email);
        var session = new TestSession(factory);
        (await session.LoginAsync(user.Email.Value)).EnsureSuccessStatusCode();
        return (user, session);
    }
}
