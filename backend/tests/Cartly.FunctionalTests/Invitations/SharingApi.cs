using Cartly.FunctionalTests.ShoppingLists;
using Cartly.Web.Endpoints.Invitations;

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
            $"/lists/{listId}/invitations",
            ShoppingListApi.Body(invitation)
        );

    public static Task<HttpResponseMessage> AcceptAsync(TestSession session, string token) =>
        session.Client.PostAsync(
            "/invitations/accept",
            ShoppingListApi.Body(new { token }),
            TestContext.Current.CancellationToken
        );

    /// <summary>A list owned by <c>owner</c>, shared with a new user with <paramref name="role"/>.</summary>
    public static async Task<(Guid ListId, TestUser Member, TestSession MemberSession)> SharedAsync(
        CustomWebApplicationFactory<Program> factory,
        TestSession owner,
        string role
    )
    {
        var list = await ShoppingListApi.WithCheckedItemAsync(owner);
        var invitation = await InviteAsync(owner, list.Id, new { role });
        var (member, session) = await factory.CreateSignedInSessionAsync();
        (await AcceptAsync(session, invitation.Token)).EnsureSuccessStatusCode();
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
