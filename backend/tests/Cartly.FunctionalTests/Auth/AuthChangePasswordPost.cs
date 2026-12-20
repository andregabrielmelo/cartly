using Cartly.UseCases.Authentication;

namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthChangePasswordPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private const string NewPassword = "an entirely new passphrase";

    [Fact]
    public async Task ChangesThePasswordAndKeepsThisSessionSignedIn()
    {
        var (user, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.ChangePasswordAsync(
            CustomWebApplicationFactory<Program>.Password,
            NewPassword
        );

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        session.LastSetCookies.ShouldContain(header =>
            header.StartsWith($"{TestSession.SessionCookieName}=")
        );
        (
            await session.Client.GetAsync("/users/me", TestContext.Current.CancellationToken)
        ).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await new TestSession(factory).LoginAsync(user.Email.Address)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await new TestSession(factory).LoginAsync(user.Email.Address, NewPassword)
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ReturnsBadRequestWithItsMessageGivenAWrongCurrentPassword()
    {
        var (user, session) = await factory.CreateSignedInSessionAsync();

        var response = await session.ChangePasswordAsync("not my password", NewPassword);

        // Identity's PasswordMismatch maps to AccountErrors.CurrentPasswordIncorrect
        // (IdentityResultExtensions).
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetail.OfAsync(response)).ShouldBe(
            AccountErrors.CurrentPasswordIncorrect.Description
        );
        (
            await new TestSession(factory).LoginAsync(user.Email.Address, NewPassword)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ReturnsUnauthorizedWhenNotSignedIn()
    {
        var response = await new TestSession(factory).ChangePasswordAsync(
            CustomWebApplicationFactory<Program>.Password,
            NewPassword
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
