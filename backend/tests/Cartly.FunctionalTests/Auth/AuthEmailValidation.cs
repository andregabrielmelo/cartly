using System.Text.Json;
using Cartly.Core.ValueObjects;

namespace Cartly.FunctionalTests.Auth;

/// <summary>
/// Every anonymous endpoint that takes an email refuses a malformed one as its own field, through
/// the one rule in <c>EmailValidatorExtensions</c>, before it reaches <c>EmailAddress.From</c>.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthEmailValidation(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private const string Password = "long enough password";

    private async Task<HttpResponseMessage> PostAsync(string route, string email) =>
        await new TestSession(factory).Client.PostAsJsonAsync(
            route,
            // Each route reads the fields it knows.
            new
            {
                email,
                name = "Ada",
                password = Password,
                code = "code",
                newPassword = Password,
            },
            TestContext.Current.CancellationToken
        );

    [Theory]
    [InlineData("/auth/register")]
    [InlineData("/auth/login")]
    [InlineData("/auth/token")]
    [InlineData("/auth/forgot-password")]
    [InlineData("/auth/resend-confirmation")]
    [InlineData("/auth/reset-password")]
    public async Task NamesTheEmailFieldOnEveryRoute(string route)
    {
        // Valid to FluentValidation's own EmailAddress(), which only looks for the @.
        var response = await PostAsync(route, "ada@localhost");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(
            TestContext.Current.CancellationToken
        );
        body.GetProperty("errors")
            .GetProperty("email")[0]
            .GetString()
            .ShouldBe(EmailAddress.InvalidMessage);
    }

    [Theory]
    [InlineData("a b@example.com")]
    [InlineData("ada..b@example.com")]
    [InlineData("ada@example..com")]
    [InlineData("ada,bob@example.com")]
    [InlineData("<ada@example.com")]
    public async Task CreatesNoAccountForAMalformedEmail(string email)
    {
        (await PostAsync("/auth/register", email)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RefusesAnEmailLongerThanSmtpCarries()
    {
        var email = new string('a', 300) + "@example.com";

        (await PostAsync("/auth/register", email)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
