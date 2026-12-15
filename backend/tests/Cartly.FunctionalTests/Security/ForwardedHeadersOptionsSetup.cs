using Cartly.Web.Configurations;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cartly.FunctionalTests.Security;

/// <summary>
/// Which peers the API takes <c>X-Forwarded-For</c>, <c>X-Forwarded-Proto</c> and
/// <c>X-Forwarded-Prefix</c> from: only the proxies and networks in <c>ForwardedHeaders</c>, and
/// nobody when none is listed. A deployment behind a Docker network lists that network's subnet,
/// and the API walks back through every hop in it.
/// </summary>
public class ForwardedHeadersOptionsSetup
{
    [Fact]
    public void TrustsOnlyTheConfiguredNetwork()
    {
        var options = OptionsFor(new() { ["ForwardedHeaders:KnownNetworks:0"] = "172.30.0.0/24" });

        options.KnownIPNetworks.ShouldBe([System.Net.IPNetwork.Parse("172.30.0.0/24")]);
        options.KnownProxies.ShouldBeEmpty();
        options.ForwardedHeaders.ShouldBe(
            ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedPrefix
        );
    }

    [Fact]
    public void TrustsOnlyTheConfiguredProxy()
    {
        var options = OptionsFor(new() { ["ForwardedHeaders:KnownProxies:0"] = "10.0.0.4" });

        options.KnownProxies.ShouldBe([IPAddress.Parse("10.0.0.4")]);
        options.KnownIPNetworks.ShouldBeEmpty();
        options.ForwardedHeaders.ShouldBe(
            ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedPrefix
        );
    }

    [Fact]
    public void ForwardsNothingWithoutAKnownProxyOrNetwork()
    {
        // ASP.NET Core's default trusts loopback; with nothing listed, no peer picks its address.
        var options = OptionsFor([]);

        options.KnownProxies.ShouldBeEmpty();
        options.KnownIPNetworks.ShouldBeEmpty();
        options.ForwardedHeaders.ShouldBe(ForwardedHeaders.None);
    }

    [Fact]
    public async Task UnwindsEveryTrustedHopBehindNginxAndTheGateway()
    {
        // Production: nginx, on the host, reaches the gateway through Docker's port mapping, from
        // the Compose network's gateway address (172.30.0.1); the gateway appends that peer and
        // its scheme to what nginx set, and connects to the API from its own address.
        var context = await ForwardAsync(
            peer: "172.30.0.3",
            forwardedFor: "198.51.100.7, 172.30.0.1",
            forwardedProto: "https, http"
        );

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse("198.51.100.7"));
        context.Request.Scheme.ShouldBe("https");
        context.Request.PathBase.Value.ShouldBe("/api");
    }

    [Fact]
    public async Task IgnoresWhatTheClientWroteBeyondTheTrustedHops()
    {
        // A client's own X-Forwarded-For, if a proxy kept it: the walk stops at the first address
        // outside the trusted network, the real client.
        var context = await ForwardAsync(
            peer: "172.30.0.3",
            forwardedFor: "203.0.113.9, 198.51.100.7, 172.30.0.1",
            forwardedProto: "https, https, http"
        );

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse("198.51.100.7"));
    }

    [Fact]
    public async Task IgnoresTheHeadersFromAPeerOutsideTheTrustedNetwork()
    {
        var context = await ForwardAsync(
            peer: "198.51.100.7",
            forwardedFor: "203.0.113.9",
            forwardedProto: "https"
        );

        context.Connection.RemoteIpAddress.ShouldBe(IPAddress.Parse("198.51.100.7"));
        context.Request.Scheme.ShouldBe("http");
    }

    private static async Task<HttpContext> ForwardAsync(
        string peer,
        string forwardedFor,
        string forwardedProto
    )
    {
        var options = OptionsFor(new() { ["ForwardedHeaders:KnownNetworks:0"] = "172.30.0.0/24" });
        var middleware = new ForwardedHeadersMiddleware(
            _ => Task.CompletedTask,
            NullLoggerFactory.Instance,
            Options.Create(options)
        );
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(peer);
        context.Request.Scheme = "http";
        context.Request.Headers["X-Forwarded-For"] = forwardedFor;
        context.Request.Headers["X-Forwarded-Proto"] = forwardedProto;
        context.Request.Headers["X-Forwarded-Prefix"] = "/api";

        await middleware.Invoke(context);
        return context;
    }

    private static ForwardedHeadersOptions OptionsFor(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var provider = new ServiceCollection()
            .AddSingleton<IHostEnvironment>(
                new HostingEnvironment { EnvironmentName = Environments.Production }
            )
            .AddOptionConfigurations(configuration, NullLogger<Program>.Instance)
            .AddRateLimitingConfigurations(NullLogger<Program>.Instance)
            .BuildServiceProvider();
        return provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }
}
