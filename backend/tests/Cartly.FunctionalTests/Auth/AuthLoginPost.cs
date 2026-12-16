using System.Text.Json;
using Cartly.UseCases.Authentication;

namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthLoginPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Fact]
    public async Task SignsInWithAStrictHttpOnlySecureSessionCookie()
    {
        var user = await factory.CreateUserAsync();
        var session = new TestSession(factory);

        var response = await session.LoginAsync(user.Email.Address, fetchAntiforgeryToken: false);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var setCookie = session.LastSetCookies.Single(header =>
            header.StartsWith($"{TestSession.SessionCookieName}=", StringComparison.Ordinal)
        );
        setCookie.ShouldContain("httponly", Case.Insensitive);
        setCookie.ShouldContain("secure", Case.Insensitive);
        setCookie.ShouldContain("samesite=strict", Case.Insensitive);
        setCookie.ShouldContain("path=/", Case.Insensitive);
        setCookie.ShouldContain("expires=", Case.Insensitive); // persistent: survives a restart
        (
            await session.Client.GetAsync("/users/me", TestContext.Current.CancellationToken)
        ).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SetsNoCookieGivenAWrongPassword()
    {
        var user = await factory.CreateUserAsync();
        var session = new TestSession(factory);

        await session.LoginAsync(user.Email.Address, "wrong-password");

        session.SessionCookie.ShouldBeNull();
    }

    [Fact]
    public async Task ReturnsUnauthorizedGivenAWrongPassword()
    {
        var user = await factory.CreateUserAsync();

        var response = await new TestSession(factory).LoginAsync(
            user.Email.Address,
            "wrong-password"
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DetailOf(response)).ShouldBe(AccountErrors.WrongCredentials.Description);
    }

    [Fact]
    public async Task AnswersAnUnknownEmailLikeAWrongPassword()
    {
        var user = await factory.CreateUserAsync();

        var wrongPassword = await new TestSession(factory).LoginAsync(
            user.Email.Address,
            "wrong-password"
        );
        var unknownEmail = await new TestSession(factory).LoginAsync(
            $"nobody-{Guid.NewGuid():N}@example.com",
            "wrong-password"
        );

        unknownEmail.StatusCode.ShouldBe(wrongPassword.StatusCode);
        (await DetailOf(unknownEmail)).ShouldBe(await DetailOf(wrongPassword));
    }

    [Fact]
    public async Task LocksTheAccountOutAfterFiveWrongPasswords()
    {
        var user = await factory.CreateUserAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await new TestSession(factory).LoginAsync(user.Email.Address, "wrong-password");
        }

        var response = await new TestSession(factory).LoginAsync(user.Email.Address);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnInvalidEmail()
    {
        var response = await new TestSession(factory).LoginAsync("not-an-email", "any-password");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    /// <summary>The problem details' <c>detail</c>, the message the client shows.</summary>
    private static async Task<string?> DetailOf(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
}
