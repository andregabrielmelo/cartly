namespace Cartly.GatewayTests;

/// <summary>Every response gets the edge's headers, replacing any the API sent.</summary>
public class SecurityHeaders(GatewayFixture gateway)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/lists/abc")]
    [InlineData("/api/users/me")]
    public async Task AreSentForTheAppAndTheApi(string path)
    {
        var response = await GetAsync(path);

        Header(response, "Content-Security-Policy")
            .ShouldStartWith("default-src 'self'; script-src 'self';");
        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "Referrer-Policy").ShouldBe("strict-origin-when-cross-origin");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Strict-Transport-Security")
            .ShouldBe("max-age=31536000; includeSubDomains");
        response.Headers.Contains("Server").ShouldBeFalse();
    }

    [Fact]
    public async Task GiveTheApiReferenceItsOwnContentSecurityPolicy()
    {
        var response = await GetAsync("/api/scalar/v1");

        Header(response, "Content-Security-Policy")
            .ShouldContain("script-src 'self' 'unsafe-inline'");
    }

    private Task<HttpResponseMessage> GetAsync(string path) =>
        gateway.CreateClient().GetAsync(path, TestContext.Current.CancellationToken);

    private static string Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
        || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : string.Empty;
}
