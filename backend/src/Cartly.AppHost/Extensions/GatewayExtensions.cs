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
    /// The API reference's Content Security Policy: Scalar's page starts with an inline module
    /// script, and its bundle uses <c>data:</c> fonts and <c>blob:</c> workers. Only its route
    /// gets it, so the app's policy stays strict.
    /// </summary>
    private const string ApiReferenceContentSecurityPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; "
        + "img-src 'self' data:; font-src 'self' data:; connect-src 'self'; "
        + "worker-src 'self' blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'";

    /// <summary>
    /// Routes <c>/api</c> to the API and everything else to the Angular app, with the security
    /// headers. Proxying the app too, rather than serving its files here, puts the headers on
    /// index.html: YARP's transforms reach only proxied responses. The order makes the API
    /// reference win over /api, /api win over the app, and only extensionless paths (the app's
    /// routes) fall back to index.html, so a missing file stays a 404.
    /// </summary>
    public static IResourceBuilder<YarpResource> WithCartlyRoutes(
        this IResourceBuilder<YarpResource> gateway,
        IResourceBuilder<IResourceWithServiceDiscovery> api,
        IResourceBuilder<IResourceWithServiceDiscovery> frontend
    ) =>
        gateway.WithConfiguration(yarp =>
        {
            // Scalar's page runs an inline script, which the app's CSP blocks.
            yarp.AddRoute("/api/scalar/{**catch-all}", api)
                .WithApiForwarding()
                .WithSecurityHeaders(ApiReferenceContentSecurityPolicy)
                .WithOrder(0);
            yarp.AddRoute("/api/{**catch-all}", api)
                .WithApiForwarding()
                .WithSecurityHeaders()
                .WithOrder(1);
            yarp.AddRoute("/{**path:nonfile}", frontend)
                .WithTransformPathSet("/index.html")
                .WithSecurityHeaders()
                .WithOrder(2);
            yarp.AddRoute("/{**catch-all}", frontend).WithSecurityHeaders().WithOrder(3);
        });

    /// <summary>
    /// Forwards the route to the API: strips the <c>/api</c> prefix and tells the API about it
    /// and about the hops before it.
    /// </summary>
    public static YarpRoute WithApiForwarding(this YarpRoute route) =>
        route
            .WithTransformPathRemovePrefix("/api")
            // Appended to what nginx set (the client and https), so the API walks back through
            // both hops on the Compose network to the client. YARP's own prefix is the request's
            // PathBase, empty here: send the stripped one.
            .WithTransformXForwarded(
                "X-Forwarded-",
                ForwardedTransformActions.Append,
                xPrefix: ForwardedTransformActions.Off
            )
            // Set, not appended to a prefix the client sent.
            .WithTransformRequestHeader("X-Forwarded-Prefix", "/api", append: false);

    /// <summary>
    /// Sets the security headers, with the app's Content Security Policy, on every response of
    /// the route, errors included, replacing any the destination sent (the API's own HSTS).
    /// </summary>
    public static YarpRoute WithSecurityHeaders(this YarpRoute route) =>
        route.WithSecurityHeaders(ContentSecurityPolicy);

    /// <summary>
    /// Sets the security headers as <see cref="WithSecurityHeaders(YarpRoute)"/> does, with
    /// <paramref name="contentSecurityPolicy"/> in place of the app's, for a page the app's
    /// policy would block.
    /// </summary>
    public static YarpRoute WithSecurityHeaders(
        this YarpRoute route,
        string contentSecurityPolicy
    ) =>
        route
            .WithTransformResponseHeader(
                "Content-Security-Policy",
                contentSecurityPolicy,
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
            (_, service) => service.Ports = [$"127.0.0.1:{hostPort}:{containerPort}"]
        );
    }
}
