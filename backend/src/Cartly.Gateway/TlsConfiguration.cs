using System.Net.Security;
using System.Security.Authentication;
using Microsoft.AspNetCore.Server.Kestrel.Https;

namespace Cartly.Gateway;

/// <summary>
/// TLS for every HTTPS endpoint: TLS 1.2 and 1.3 only and, on Linux (the container), forward
/// secrecy and AEAD ciphers only, Mozilla's "intermediate" list without DHE. Elsewhere .NET can't
/// set a cipher list and uses the operating system's.
/// </summary>
public static class TlsConfiguration
{
    public static void Apply(HttpsConnectionAdapterOptions https)
    {
        ArgumentNullException.ThrowIfNull(https);
        https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
        if (OperatingSystem.IsLinux())
        {
            var ciphers = Ciphers();
            https.OnAuthenticate = (_, options) => options.CipherSuitesPolicy = ciphers;
        }
    }

    // On Linux the policy lists TLS 1.3's suites too, or TLS 1.3 has none.
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private static CipherSuitesPolicy Ciphers() =>
        new([
            TlsCipherSuite.TLS_AES_128_GCM_SHA256,
            TlsCipherSuite.TLS_AES_256_GCM_SHA384,
            TlsCipherSuite.TLS_CHACHA20_POLY1305_SHA256,
            TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256,
            TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256,
            TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_AES_256_GCM_SHA384,
            TlsCipherSuite.TLS_ECDHE_RSA_WITH_AES_256_GCM_SHA384,
            TlsCipherSuite.TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256,
            TlsCipherSuite.TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256,
        ]);
}
