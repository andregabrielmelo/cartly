using Cartly.Core.Aggregates.InvitationAggregate;
using Cartly.FunctionalTests.ShoppingLists;
using Cartly.Infrastructure.Data;
using Cartly.Web.Endpoints.Invitations.Create;
using Microsoft.EntityFrameworkCore;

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

    /// <summary>
    /// Whether the invitation is still stored. The API answers the same for one that's gone as for
    /// one whose list is, so this asks the database.
    /// </summary>
    public static async Task<bool> InvitationExistsAsync(
        CustomWebApplicationFactory<Program> factory,
        Guid invitationId
    )
    {
        using var scope = factory.Services.CreateScope();
        var id = InvitationId.From(invitationId);
        return await scope
            .ServiceProvider.GetRequiredService<ApplicationDatabaseContext>()
            .Invitations.AnyAsync(
                invitation => invitation.Id == id,
                TestContext.Current.CancellationToken
            );
    }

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
        (await session.LoginAsync(user.Email.Address)).EnsureSuccessStatusCode();
        return (user, session);
    }
}
