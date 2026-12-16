using Cartly.UseCases.Authentication;

namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthResetPasswordPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private const string NewPassword = "an entirely new passphrase";

    private async Task<IReadOnlyDictionary<string, string>> ResetLinkFor(TestUser user)
    {
        await factory
            .CreateClient()
            .PostAsJsonAsync(
                "/auth/forgot-password",
                new { email = user.Email.Address },
                TestContext.Current.CancellationToken
            );
        return factory.EmailSender.LastLinkParamsTo(user.Email.Address);
    }

    private Task<HttpResponseMessage> Reset(string email, string code, string newPassword) =>
        factory
            .CreateClient()
            .PostAsJsonAsync(
                "/auth/reset-password",
                new
                {
                    email,
                    code,
                    newPassword,
                },
                TestContext.Current.CancellationToken
            );

    [Fact]
    public async Task SetsTheNewPassword()
    {
        var user = await factory.CreateUserAsync();
        var link = await ResetLinkFor(user);

        (await Reset(link["email"], link["code"], NewPassword)).StatusCode.ShouldBe(
            HttpStatusCode.NoContent
        );

        (await new TestSession(factory).LoginAsync(user.Email.Address)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await new TestSession(factory).LoginAsync(user.Email.Address, NewPassword)
        ).StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task ReturnsBadRequestWithItsMessageGivenAMangledCode()
    {
        var user = await factory.CreateUserAsync();

        var response = await Reset(user.Email.Address, "not base64!", NewPassword);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetail.OfAsync(response)).ShouldBe(AccountErrors.InvalidCode.Description);
    }

    [Fact]
    public async Task ReturnsBadRequestWithItsMessageGivenAWrongCode()
    {
        var user = await factory.CreateUserAsync();

        var response = await Reset(user.Email.Address, "bm90LXRoZS1jb2Rl", NewPassword);

        // Identity's InvalidToken maps to AccountErrors.InvalidCode (IdentityResultExtensions).
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemDetail.OfAsync(response)).ShouldBe(AccountErrors.InvalidCode.Description);
        (
            await new TestSession(factory).LoginAsync(user.Email.Address, NewPassword)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAShortPassword()
    {
        var user = await factory.CreateUserAsync();
        var link = await ResetLinkFor(user);

        (await Reset(link["email"], link["code"], "short")).StatusCode.ShouldBe(
            HttpStatusCode.BadRequest
        );
    }
}
