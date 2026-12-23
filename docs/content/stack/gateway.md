---
title: "The gateway (YARP)"
weight: 60
aliases: ["/stack/nginx/"]
---

# The gateway (YARP)

## Overview
[YARP](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview) (Yet Another Reverse Proxy) is Microsoft's reverse proxy on ASP.NET Core and Kestrel. Aspire ships it as a container image, configured from the AppHost (`Aspire.Hosting.Yarp`, `AddYarp`). In Cartly's published Compose file it's the `gateway` service, the only one with a fixed host port: plain HTTP on the server's `127.0.0.1:8080`, where the nginx the server shares with other sites proxies `cartly.andremelo.me` ([ADR 043]({{< relref "architecture-decisions/adr-043-shared-nginx-edge" >}})). nginx terminates TLS; the gateway routes `/api` to the API and everything else to the Angular app's static site, and sets the security headers on every response.

It exists only in publish mode. Locally, the Angular dev server proxies `/api` to the API (`frontend/proxy.conf.mjs`), and Aspire starts everything else.

## Why Cartly uses it
Aspire publishes the app as a Docker Compose file (ADR 002), and a public site needs a proxy in front of it. TLS is the shared nginx's, since the server hosts other sites too; the rest is Cartly's own, so it lives in the AppHost:
- **One origin** for the app and `/api`. The API has no CORS, and its cookies are SameSite=Strict, so the browser must see both under one host ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})).
- **The SPA fallback:** Aspire's static-site container answers 404 for the app's routes (`/lists/…`), which must get `index.html`.
- **The security headers** the API leaves to its host: the CSP, `nosniff`, `Referrer-Policy`, `X-Frame-Options` and HSTS ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})).

The deployment used to do all of this in nginx on the server, with every container published on `127.0.0.1` and a site file kept in step with `.env`'s ports by hand. The gateway puts Cartly's routes and headers in the Compose file instead: it's declared next to the services it routes to and finds them by service discovery rather than host ports, so nginx needs one `proxy_pass` for Cartly, whatever its services.

## Configuration
- **The gateway:** the publish-mode block of `backend/src/Cartly.AppHost/AppHost.cs` (its routes and port).
- **The helpers:** `backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`, with `WithCartlyRoutes` (the routes), `WithApiForwarding` (the `/api` routes' prefix and forwarded headers), `WithSecurityHeaders` (the headers, per route, with the app's CSP or the one given) and `PublishOnLoopback` (the host port, on `127.0.0.1` only).
- **The edge:** the shared nginx, installed on the server itself, with a file per site in `/etc/nginx/sites-available` and certificates from certbot. [`deploy/nginx/`](https://github.com/andregabrielmelo/cartly/tree/main/deploy/nginx) has Cartly's site, `cartly.andremelo.me.conf`, the default site, and how to install them.
- **In `.env`:** `WEB_PORT`, the API's container port, which the gateway's route to `web` uses.

## Usage in Cartly

### Routing
Four routes, tried in their `Order`. `/api/scalar/` (the API reference's page) and `/api` go to the API with the prefix removed, the first with a CSP of its own ([Security headers](#security-headers)); a path without a file extension is one of the app's routes and gets `index.html`; anything else (`/main-….js`, `/favicon.ico`) is a file of the static site, so a missing one stays a 404:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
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
```

`nonfile` is an ASP.NET Core route constraint: it matches a path whose last segment has no extension. The gateway reaches `web` and `angular` by service discovery, by their Compose service names, so neither has a host port.

### Forwarded headers
A request passes two proxies before the API: nginx, which overwrites any `X-Forwarded-For` the client sent with the client's address and sends `X-Forwarded-Proto: https`, then the gateway. nginx runs on the host and reaches the gateway through Docker's port mapping, so the gateway's peer is the Compose network's gateway address (`172.30.0.1` for `172.30.0.0/24`). On the `/api` routes, `WithApiForwarding` appends that peer and its own scheme, and sets the prefix it stripped:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
.WithTransformXForwarded(
    "X-Forwarded-",
    ForwardedTransformActions.Append,
    xPrefix: ForwardedTransformActions.Off
)
// Set, not appended to a prefix the client sent.
.WithTransformRequestHeader("X-Forwarded-Prefix", "/api", append: false);
```

YARP's own `X-Forwarded-Prefix` would be the request's `PathBase`, which is empty at the gateway, so it's off and the route sets `/api` itself. The API turns it into its `PathBase`, so the API reference links under `/api` ([API Reference]({{< relref "stack/openapi" >}})).

So the API gets `X-Forwarded-For: <client>, 172.30.0.1` and `X-Forwarded-Proto: https, http`. It honors them only from the proxies and networks in `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks` ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})), and walks back through every hop it trusts (`ForwardLimit = null`): the gateway, then the network's gateway address, then the client, with `https`. It stops at the first address it doesn't trust, so a client can't pick its own address (and with it, its rate-limit partition) even through a proxy that kept what it sent. The gateway can't decide this itself: the YARP image's only switch, `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, trusts every peer. The AppHost pins the Compose network's subnet to the `compose-subnet` parameter (`COMPOSE_SUBNET` in `.env`, `ConfigureComposeFile`) and passes the same value to `web` as `ForwardedHeaders__KnownNetworks__0`, since the gateway's address on that network isn't fixed. It also removes Aspire's `ASPNETCORE_FORWARDEDHEADERS_ENABLED` from `web`, which would add a second forwarded-headers middleware. Without the subnet, the API sees every request as plain HTTP from the gateway: antiforgery, whose cookie is always `Secure`, refuses to issue tokens (a 500 on `/auth/antiforgery-token`), every anonymous client shares the gateway's rate-limit partition, and the API reference's links miss the `/api` prefix.

### Security headers
`WithSecurityHeaders` sets the same five headers on every route, the app and the API alike, on every response (`ResponseCondition.Always`, errors included), replacing any the destination sent, such as the API's own HSTS:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
public static YarpRoute WithSecurityHeaders(this YarpRoute route) =>
    route.WithSecurityHeaders(ContentSecurityPolicy);
// ...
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
```

The CSP is the one the Angular dev server sends (`frontend/angular.json`), without its live-reload sources. The one exception is the API reference: Scalar's page at `/api/scalar/v1` starts with an inline module script, and its bundle uses `data:` fonts and `blob:` workers, so its route passes `ApiReferenceContentSecurityPolicy` to `WithSecurityHeaders`: the same headers with a CSP that also allows `'unsafe-inline'` scripts, `data:` fonts and `blob:` workers. Only that route gets it, so the app's own CSP stays strict. YARP's transforms reach only proxied responses, which is why the gateway proxies the app to the static-site container rather than serving its files itself: `index.html` gets the headers too.

### The host port
The gateway serves plain HTTP on YARP's own port, 5000, published as the server's `127.0.0.1:8080` only, where nginx proxies to it. Aspire's Compose publisher has no host address for a published port (an external endpoint comes out as `"port:targetPort"`, on every interface, which Docker opens past ufw), so `PublishOnLoopback` writes the service's ports itself:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
return gateway.PublishAsDockerComposeService(
    (_, service) => service.Ports = [$"127.0.0.1:{hostPort}:{containerPort}"]
);
```

The published file has `ports: ["127.0.0.1:8080:5000"]` for `gateway`. nginx's certificate and HTTP-to-HTTPS redirect cover Cartly with nothing in the Compose file.

## Project conventions
- **Change the gateway in the AppHost,** then publish and copy the Compose file. The server's `docker-compose.yaml` is never edited by hand.
- **Every route gets `WithSecurityHeaders()`,** or `WithSecurityHeaders(ApiReferenceContentSecurityPolicy)` for the API reference's page. A route without it serves responses without the CSP or HSTS. Never loosen the app's CSP for one page: give that page a route of its own.
- **New public routes** under `/api` need nothing in the gateway. A route that must not be public is refused by the API itself, not hidden at the edge.
- **Codes and tokens go in link fragments** (`/invite#t=…`, `/auth/reset-password#email=…&code=…`). Browsers never send the fragment, so no proxy or server log records it.

## Gotchas and limitations
- **Scalar's route must come before `/api`.** Without the `/api/scalar/` route, or ordered after `/api`, Scalar's page gets the app's CSP (`script-src 'self'`), the browser refuses its inline script, and the page stays blank.
- **Check through nginx.** A request straight to `127.0.0.1:8080` on the server has no `X-Forwarded-Proto: https`, so the API sees plain HTTP and antiforgery won't issue tokens to it. `curl https://cartly.andremelo.me/...` is the real path.
- **Port 8080 on the host's loopback is Cartly's.** Another site behind the same nginx needs a port of its own.
- **The static site's endpoint needs `http` as its scheme.** `PublishAsStaticWebsite` declares it as `tcp`, and the gateway's routes then fail to resolve it ("Cannot find a http or https endpoint"); the AppHost sets the scheme.
- **The image is a preview.** Aspire picks the YARP image (`mcr.microsoft.com/dotnet/nightly/yarp`, a `-preview` tag); a new Aspire version can change it.
- **HSTS is sticky.** Browsers remember it for `max-age`, so add `includeSubDomains` only once every subdomain serves HTTPS. The gateway sends it over plain HTTP to nginx, which passes it on over HTTPS, where browsers honor it.
- **DNS must point at this server** before certbot can get the certificate. Check with `dig +short cartly.andremelo.me`.

## Further reading
- [YARP overview](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview), its [transforms](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/transforms) and [route matching](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/config-files)
- [Aspire YARP integration](https://learn.microsoft.com/dotnet/aspire/proxies/yarp-integration)
- nginx's [proxy module](https://nginx.org/en/docs/http/ngx_http_proxy_module.html) and [how it picks a server](https://nginx.org/en/docs/http/request_processing.html), and [certbot's user guide](https://eff-certbot.readthedocs.io/en/stable/using.html)
- [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)
