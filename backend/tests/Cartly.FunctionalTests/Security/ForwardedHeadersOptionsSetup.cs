using Cartly.Web.Configurations;
using Microsoft.AspNetCore.Builder;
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
/// nobody when none is listed. The Compose
/// deployment trusts its network's subnet, where the host's nginx connects from.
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
