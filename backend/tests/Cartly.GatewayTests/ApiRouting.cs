namespace Cartly.GatewayTests;

/// <summary>/api goes to the API with the prefix stripped, and with the forwarded headers it trusts.</summary>
public class ApiRouting(GatewayFixture gateway)
{
    [Fact]
    public async Task StripsThePrefixAndKeepsTheQuery()
    {
        var echo = await GetEchoAsync("/api/users/me?page=2");

        echo.Path.ShouldBe("/users/me");
        echo.Query.ShouldBe("?page=2");
    }

    [Fact]
    public async Task SendsThePrefixTheSchemeAndTheHost()
    {
        var echo = await GetEchoAsync("/api/users/me");

        echo.Headers["X-Forwarded-Prefix"].ShouldBe("/api");
        echo.Headers["X-Forwarded-Proto"].ShouldBe("https");
        echo.Headers["Host"].ShouldBe(GatewayFixture.Host);
    }

    [Fact]
    public async Task ReplacesAForwardedForTheClientSent()
    {
        var echo = await GetEchoAsync("/api/users/me", request =>
            request.Headers.Add("X-Forwarded-For", "203.0.113.9")
        );

        echo.Headers.GetValueOrDefault("X-Forwarded-For", string.Empty)
            .ShouldNotContain("203.0.113.9");
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task HidesTheRouteListing(string method)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/api/_test_url_cache_");

        var response = await gateway
            .CreateClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<UpstreamEcho> GetEchoAsync(
        string path,
        Action<HttpRequestMessage>? configure = null
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        configure?.Invoke(request);
        var response = await gateway
            .CreateClient()
            .SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var echo = await response.Content.ReadFromJsonAsync<UpstreamEcho>(
            TestContext.Current.CancellationToken
        );
        echo.ShouldNotBeNull();
        return echo;
    }
}
