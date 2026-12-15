using Aspire.Hosting.Docker;

namespace Cartly.AppHost.Extensions;

/// <summary>The published Compose network, which the API trusts as its proxy's.</summary>
internal static class ComposeNetworkExtensions
{
    /// <summary>
    /// Gives the environment's Compose network, the one every service joins, the subnet in
    /// <paramref name="subnet"/> (a CIDR such as <c>172.30.0.0/24</c>), so the API can trust exactly
    /// that network as the gateway's. The subnet is the parameter's <c>.env</c> variable, which the
    /// API's <c>ForwardedHeaders__KnownNetworks__0</c> also reads. Without it, Docker picks a
    /// subnet whenever it creates the network, and the API can't know it in advance.
    /// </summary>
    public static IResourceBuilder<DockerComposeEnvironmentResource> WithNetworkSubnet(
        this IResourceBuilder<DockerComposeEnvironmentResource> compose,
        IResourceBuilder<ParameterResource> subnet
    )
    {
        // The network Aspire creates for the environment (DefaultNetworkName only names an
        // external one, which we don't use).
        const string NetworkName = "aspire";
        var variable = subnet.Resource.Name.ToUpperInvariant().Replace('-', '_');
        return compose.ConfigureComposeFile(file =>
        {
            if (!file.Networks.TryGetValue(NetworkName, out var network))
            {
                throw new InvalidOperationException(
                    $"The Compose file has no '{NetworkName}' network."
                );
            }

            network.Ipam = new() { Config = [new() { ["subnet"] = $"${{{variable}}}" }] };
        });
    }
}
