using System.Globalization;
using Cartly.UseCases.Authentication;

namespace Cartly.FunctionalTests.Auth;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AuthConfirmEmailPost(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    [Theory]
    [InlineData("bm90LXRoZS1jb2Rl")] // valid Base64Url, but not this account's code
    [InlineData("not base64!")] // a mangled link
    public async Task ReturnsBadRequestWithTheInvalidCodeGivenAWrongCode(string code)
    {
        var email = $"confirm-{Guid.NewGuid():N}@example.com";
        var session = new TestSession(factory);
        await session.RegisterAsync(email);
        var link = factory.EmailSender.LastLinkParamsTo(email);

        var response = await session.Client.PostAsJsonAsync(
            "/auth/confirm-email",
            new { userId = int.Parse(link["userId"], CultureInfo.InvariantCulture), code },
            TestContext.Current.CancellationToken
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)
        ).ShouldContain($"\"{AccountErrors.InvalidCode}\"");
    }

    [Fact]
    public async Task ReturnsBadRequestGivenAnIncompleteLink()
    {
        var response = await factory
            .CreateClient()
            .PostAsJsonAsync(
                "/auth/confirm-email",
                new { userId = 0, code = "" },
                TestContext.Current.CancellationToken
            );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
