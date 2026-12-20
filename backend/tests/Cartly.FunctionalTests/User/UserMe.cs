namespace Cartly.FunctionalTests.User;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class UserMe(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    public sealed record MeBody(
        int Id,
        string Name,
        string Email,
        List<string> Permissions,
        DateTimeOffset? GuestExpiresAt
    );

    [Fact]
    public async Task ReturnsTheSignedInMemberWhoMayOnlyInviteByEmail()
    {
        var (user, session) = await factory.CreateSignedInSessionAsync();

        var me = await session.Client.GetAndDeserializeAsync<MeBody>("/users/me");

        me.Id.ShouldBe(user.Id.Value);
        me.Email.ShouldBe(user.Email.Address);
        me.Permissions.ShouldBe([Permission.InvitationsEmail.Value]);
        me.GuestExpiresAt.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnsEveryPermissionForAnAdmin()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync(Role.Admin);

        var me = await session.Client.GetAndDeserializeAsync<MeBody>("/users/me");

        me.Permissions.ShouldBe(
            Permission.List.Select(permission => permission.Value).Order(StringComparer.Ordinal)
        );
    }

    [Fact]
    public async Task ReturnsUnauthorizedWhenNotSignedIn()
    {
        await new TestSession(factory).Client.GetAndEnsureUnauthorizedAsync("/users/me");
    }
}
