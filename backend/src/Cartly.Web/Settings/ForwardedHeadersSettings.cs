namespace Cartly.Web.Settings;

/// <summary>
/// The reverse proxies whose <c>X-Forwarded-For</c> and <c>X-Forwarded-Proto</c> the API trusts
/// (<c>ForwardedHeaders</c> in appsettings), by address or by network. Only they can set the client
/// address the rate limiter partitions by; from anyone else the headers are ignored. Empty by
/// default: Development trusts loopback (the Angular dev server's proxy), and the Compose
/// deployment trusts its network's subnet (the host's nginx connects from it).
/// </summary>
public sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    /// <summary>IP addresses, such as <c>10.0.0.4</c> or <c>::1</c>.</summary>
    public List<string> KnownProxies { get; set; } = [];

    /// <summary>
    /// CIDR networks, such as <c>172.30.0.0/24</c>: the network the reverse proxy connects from,
    /// when its address isn't fixed. Keep it as narrow as the deployment allows.
    /// </summary>
    public List<string> KnownNetworks { get; set; } = [];
}
