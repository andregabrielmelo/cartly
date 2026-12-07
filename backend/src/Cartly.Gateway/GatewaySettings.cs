namespace Cartly.Gateway;

/// <summary>The gateway's own settings, section <c>Gateway</c>.</summary>
public sealed class GatewaySettings
{
    public const string SectionName = "Gateway";

    /// <summary>
    /// The folder certbot writes its HTTP-01 challenge files to (<c>certbot --webroot</c>), served at
    /// <c>/.well-known/acme-challenge/</c>. In the Compose deployment it's the host's
    /// <c>GATEWAY_ACME_DIR</c>, mounted at <c>/acme</c>. Without it, no challenges are served.
    /// </summary>
    public string? AcmeChallengePath { get; set; }
}
