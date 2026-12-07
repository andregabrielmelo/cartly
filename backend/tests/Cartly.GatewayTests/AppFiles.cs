using System.Net.Http.Headers;

namespace Cartly.GatewayTests;

/// <summary>
/// The Angular app's files: its routes get index.html, a missing file stays a 404, hashed bundles
/// are kept a year and everything else revalidates, compressed when the browser asks.
/// </summary>
public class AppFiles(GatewayFixture gateway)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/lists/abc")]
    public async Task ServesIndexHtmlForTheAppsRoutes(string path)
    {
        var response = await GetAsync(path);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("text/html");
        response.Headers.CacheControl?.ToString().ShouldBe("no-cache");
    }

    [Fact]
    public async Task KeepsTheNotFoundOfAMissingFile()
    {
        var response = await GetAsync("/missing.js");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task KeepsHashedBundlesForAYear()
    {
        var response = await GetAsync("/" + GatewayFixture.HashedBundle);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().ShouldBe("public, max-age=31536000, immutable");
    }

    [Fact]
    public async Task RevalidatesFilesWithoutAHash()
    {
        var response = await GetAsync("/favicon.svg");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().ShouldBe("no-cache");
    }

    [Fact]
    public async Task CompressesWhenAsked()
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/" + GatewayFixture.HashedBundle
        );
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        var response = await gateway
            .CreateClient()
            .SendAsync(request, TestContext.Current.CancellationToken);

        response.Content.Headers.ContentEncoding.ShouldBe(["gzip"]);
    }

    private Task<HttpResponseMessage> GetAsync(string path) =>
        gateway.CreateClient().GetAsync(path, TestContext.Current.CancellationToken);
}
