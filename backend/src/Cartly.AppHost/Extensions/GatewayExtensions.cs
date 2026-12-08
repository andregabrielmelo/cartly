using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;
using Yarp.ReverseProxy.Transforms;

namespace Cartly.AppHost.Extensions;

/// <summary>
/// The published gateway: Aspire's YARP container (Kestrel), the only service the internet
/// reaches. It terminates TLS, routes <c>/api</c> to the API and everything else to the Angular
/// app, and sets the security headers on every response.
/// </summary>
internal static class GatewayExtensions
{
    /// <summary>
    /// The app's Content Security Policy: the Angular dev server's (frontend/angular.json) without
    /// the <c>ws:</c>/<c>wss:</c> its live reload needs.
    /// </summary>
    private const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; "
        + "base-uri 'self'; frame-ancestors 'none'";

    /// <summary>Where the certificate's folder is mounted inside the container.</summary>
    private const string CertificatesPath = "/certs";

    /// <summary>
    /// Sets the security headers on every response of the route, errors included, replacing any
    /// the destination sent (the API's own HSTS).
    /// </summary>
    public static YarpRoute WithSecurityHeaders(this YarpRoute route) =>
        route
            .WithTransformResponseHeader(
                "Content-Security-Policy",
                ContentSecurityPolicy,
                append: false,
                ResponseCondition.Always
            )
            .WithTransformResponseHeader(
                "X-Content-Type-Options",
                "nosniff",
                append: false,
                ResponseCondition.Always
            )
            .WithTransformResponseHeader(
                "Referrer-Policy",
                "strict-origin-when-cross-origin",
                append: false,
                ResponseCondition.Always
            )
            .WithTransformResponseHeader(
                "X-Frame-Options",
                "DENY",
                append: false,
                ResponseCondition.Always
            )
            .WithTransformResponseHeader(
                "Strict-Transport-Security",
                "max-age=31536000",
                append: false,
                ResponseCondition.Always
            );

    /// <summary>
    /// Serves HTTPS only, on <paramref name="containerPort"/>, with the certificate's PEM files from
    /// the host's folder next to the Compose file (<c>./certs</c>, which certbot's deploy hook
    /// fills: deploy/certbot/cartly-deploy-hook.sh). Aspire's certificate APIs apply only when
    /// running locally, so Kestrel is configured directly.
    /// </summary>
    public static IResourceBuilder<YarpResource> WithHttpsCertificateFiles(
        this IResourceBuilder<YarpResource> gateway,
        int containerPort
    ) =>
        gateway
            .WithBindMount("./certs", CertificatesPath, isReadOnly: true)
            // An endpoint in Kestrel:Endpoints replaces ASPNETCORE_URLS: nothing listens on HTTP.
            .WithEnvironment(
                "Kestrel__Endpoints__https__Url",
                $"https://+:{containerPort.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            )
            .WithEnvironment(
                "Kestrel__Endpoints__https__Certificate__Path",
                $"{CertificatesPath}/fullchain.pem"
            )
            .WithEnvironment(
                "Kestrel__Endpoints__https__Certificate__KeyPath",
                $"{CertificatesPath}/privkey.pem"
            );
}
