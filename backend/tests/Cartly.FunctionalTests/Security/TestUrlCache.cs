using Microsoft.AspNetCore.Routing;

namespace Cartly.FunctionalTests.Security;

/// <summary>
/// FastEndpoints' <c>GET /_test_url_cache_</c> lists every route and endpoint type to anyone.
/// Since FastEndpoints 9.0 it is mapped only when <c>FastEndpoints:ExposeTestUrlCache</c> is
/// <c>true</c>, which Cartly never sets (ADR 012), so the route doesn't exist.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class TestUrlCache(CustomWebApplicationFactory<Program> factory)
    : IClassFixture<CustomWebApplicationFactory<Program>>
{
    private const string Route = "/_test_url_cache_";

    [Fact]
    public void IsNotMapped()
    {
        var routes = factory
            .Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Select(endpoint => $"/{endpoint.RoutePattern.RawText?.TrimStart('/')}");

        routes.ShouldNotContain(Route);
    }

    [Fact]
    public async Task AnswersNotFoundWithoutASession()
    {
        await factory.CreateClient().GetAndEnsureNotFoundAsync(Route);
    }

    [Fact]
    public async Task AnswersNotFoundToASignedInSession()
    {
        var (_, session) = await factory.CreateSignedInSessionAsync();

        await session.Client.GetAndEnsureNotFoundAsync(Route);
    }
}
