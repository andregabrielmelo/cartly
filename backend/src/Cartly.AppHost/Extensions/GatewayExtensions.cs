using System.Globalization;
using Aspire.Hosting.Yarp;
using Aspire.Hosting.Yarp.Transforms;
using Yarp.ReverseProxy.Transforms;

namespace Cartly.AppHost.Extensions;

/// <summary>
/// The published gateway: Aspire's YARP container (Kestrel), the one service the server's shared
/// nginx proxies to, over plain HTTP on loopback; nginx terminates TLS (ADR 043). It routes
/// <c>/api</c> to the API and everything else to the Angular app, and sets the security headers
/// on every response.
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
    /// Publishes the gateway's HTTP endpoint (YARP's own, container port 5000) on the host's
    /// loopback only, at <paramref name="hostPort"/>, for the shared nginx on the host. Aspire's
    /// Compose publisher has no host address for a published port (an external endpoint comes out
    /// as <c>"port:targetPort"</c>, on every interface, which Docker opens past the host's
    /// firewall), so the Compose service's ports are written here.
    /// </summary>
    public static IResourceBuilder<YarpResource> PublishOnLoopback(
        this IResourceBuilder<YarpResource> gateway,
        int hostPort
    )
    {
        var http = gateway
            .Resource.Annotations.OfType<EndpointAnnotation>()
            .Single(endpoint => endpoint.Name == "http");
        var containerPort = http.TargetPort
            ?? throw new InvalidOperationException("The gateway's http endpoint has no port.");
        return gateway.PublishAsDockerComposeService(
            (_, service) =>
                service.Ports = [
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"127.0.0.1:{hostPort}:{containerPort}"
                    ),
                ]
        );
    }
}
