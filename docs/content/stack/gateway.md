---
title: "The gateway (YARP)"
weight: 60
aliases: ["/stack/nginx/"]
---

# The gateway (YARP)

## Overview
[YARP](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview) (Yet Another Reverse Proxy) is Microsoft's reverse proxy on ASP.NET Core and Kestrel. Aspire ships it as a container image, configured from the AppHost (`Aspire.Hosting.Yarp`, `AddYarp`). In Cartly's published Compose file it's the `gateway` service, the only one the internet reaches (port 443). It terminates TLS, routes `/api` to the API and everything else to the Angular app's static site, and sets the security headers on every response.

It exists only in publish mode. Locally, the Angular dev server proxies `/api` to the API (`frontend/proxy.conf.mjs`), and Aspire starts everything else.

## Why Cartly uses it
Aspire publishes the app as a Docker Compose file (ADR 002), and a public site needs an edge in front of it:
- **TLS,** with a certificate that renews itself (certbot).
- **One origin** for the app and `/api`. The API has no CORS, and its cookies are SameSite=Strict, so the browser must see both under one host ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})).
- **The SPA fallback:** Aspire's static-site container answers 404 for the app's routes (`/lists/…`), which must get `index.html`.
- **The security headers** the API leaves to its host: the CSP, `nosniff`, `Referrer-Policy`, `X-Frame-Options` and HSTS ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})).

The deployment used to run nginx on the server for all of this, with every container published on `127.0.0.1` and a site file kept in step with `.env`'s ports by hand. The gateway puts the edge in the Compose file instead: it's declared next to the services it routes to, finds them by service discovery rather than host ports, and the server runs nothing but Docker Compose and certbot.

## Configuration
- **The gateway:** the publish-mode block of `backend/src/Cartly.AppHost/AppHost.cs` (its routes and port).
- **The helpers:** `backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`, with `WithSecurityHeaders` (the headers, per route) and `WithHttpsCertificateFiles` (Kestrel's HTTPS endpoint and the certificate's files).
- **The certificate:** Let's Encrypt's, from certbot in standalone mode on the server, copied into `~/cartly/certs` (next to `docker-compose.yaml`) by `deploy/certbot/cartly-deploy-hook.sh` after every renewal. Its header comment has the install commands, and [Deploying]({{< relref "guides/deploying#10-the-certificate" >}}) the steps.
- **In `.env`:** `GATEWAY_BINDMOUNT_0`, the host folder mounted at `/certs` (`./certs`), and `WEB_PORT`, the API's container port, which the gateway's route to `web` uses.

## Usage in Cartly

### Routing
Three routes, tried in their `Order`. `/api` goes to the API with the prefix removed; a path without a file extension is one of the app's routes and gets `index.html`; anything else (`/main-….js`, `/favicon.ico`) is a file of the static site, so a missing one stays a 404:

`backend/src/Cartly.AppHost/AppHost.cs`:
```csharp
yarp.AddRoute("/api/{**catch-all}", api)
    .WithTransformPathRemovePrefix("/api")
// ...
    .WithOrder(0);
yarp.AddRoute("/{**path:nonfile}", frontend)
    .WithTransformPathSet("/index.html")
    .WithSecurityHeaders()
    .WithOrder(1);
yarp.AddRoute("/{**catch-all}", frontend).WithSecurityHeaders().WithOrder(2);
```

`nonfile` is an ASP.NET Core route constraint: it matches a path whose last segment has no extension. The gateway reaches `web` and `angular` by service discovery, by their Compose service names, so neither has a host port.

### Forwarded headers
On the `/api` route the gateway tells the API who the client is, how they connected, and which prefix it stripped. `Set` overwrites whatever the client sent, so a client can't pick its own address (and with it, its rate-limit partition):

`backend/src/Cartly.AppHost/AppHost.cs`:
```csharp
.WithTransformXForwarded(
    "X-Forwarded-",
    ForwardedTransformActions.Set,
    xPrefix: ForwardedTransformActions.Off
)
// Set, not appended to a prefix the client sent.
.WithTransformRequestHeader("X-Forwarded-Prefix", "/api", append: false)
```

YARP's own `X-Forwarded-Prefix` would be the request's `PathBase`, which is empty at the gateway, so it's off and the route sets `/api` itself. The API turns it into its `PathBase`, so the API reference links under `/api` ([API Reference]({{< relref "stack/openapi" >}})).

The API honors them only from the proxies and networks in `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks` ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})). The AppHost pins the Compose network's subnet to the `compose-subnet` parameter (`COMPOSE_SUBNET` in `.env`, `WithNetworkSubnet`) and passes the same value to `web` as `ForwardedHeaders__KnownNetworks__0`, since the gateway's address on that network isn't fixed. It also removes Aspire's `ASPNETCORE_FORWARDEDHEADERS_ENABLED` from `web`, which would add a second forwarded-headers middleware. Without the subnet, the API sees every request as plain HTTP from the gateway: antiforgery, whose cookie is always `Secure`, refuses to issue tokens (a 500 on `/auth/antiforgery-token`), every anonymous client shares the gateway's rate-limit partition, and the API reference's links miss the `/api` prefix.

### Security headers
`WithSecurityHeaders` sets the same five headers on every route, the app and the API alike, on every response (`ResponseCondition.Always`, errors included), replacing any the destination sent, such as the API's own HSTS:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
public static YarpRoute WithSecurityHeaders(this YarpRoute route) =>
    route
        .WithTransformResponseHeader(
            "Content-Security-Policy",
            ContentSecurityPolicy,
            append: false,
            ResponseCondition.Always
        )
```

The CSP is the one the Angular dev server sends (`frontend/angular.json`), without its live-reload sources. YARP's transforms reach only proxied responses, which is why the gateway proxies the app to the static-site container rather than serving its files itself: `index.html` gets the headers too.

### TLS
The gateway serves HTTPS only. Kestrel listens on container port 8443, published as the server's 443, with the certificate's PEM files from a bind mount of the host folder in `Deployment:CertificateDirectory` (`GATEWAY_BINDMOUNT_0` in `.env`; on the server, the folder certbot's deploy hook fills). An endpoint in `Kestrel:Endpoints` replaces `ASPNETCORE_URLS`, so nothing listens on HTTP:

`backend/src/Cartly.AppHost/Extensions/GatewayExtensions.cs`:
```csharp
gateway
    .WithBindMount(hostCertificatesPath, CertificatesPath, isReadOnly: true)
// ...
    .WithEnvironment(
        "Kestrel__Endpoints__https__Certificate__Path",
        $"{CertificatesPath}/fullchain.pem"
    )
```

Aspire's own certificate APIs apply only when running locally, so the AppHost configures Kestrel directly. Only the `https` endpoint is external: `WithExternalHttpEndpoints` would publish YARP's internal HTTP endpoint too.

## Project conventions
- **Change the gateway in the AppHost,** then publish and copy the Compose file. The server's `docker-compose.yaml` is never edited by hand.
- **Every route gets `WithSecurityHeaders()`.** A route without it serves responses without the CSP or HSTS.
- **New public routes** under `/api` need nothing in the gateway. A route that must not be public is refused by the API itself, not hidden at the edge.
- **Codes and tokens go in link fragments** (`/invite#t=…`, `/auth/reset-password#email=…&code=…`). Browsers never send the fragment, so no proxy or server log records it.

## Gotchas and limitations
- **Scalar's page is blocked by the CSP.** Scalar's page at `/api/scalar/v1` starts with an inline module script, and the `/api` route sends the app's CSP (`script-src 'self'`), so the browser refuses it. The OpenAPI document (`/api/openapi/v1.json`) is unaffected. Scalar needs a route of its own, ordered before `/api`, whose CSP allows `'unsafe-inline'` scripts, as the nginx site had.
- **No HTTP.** Nothing answers on port 80, except certbot while it renews, so `http://` links fail instead of redirecting. HSTS sends returning browsers to HTTPS by themselves.
- **Kestrel reads the certificate at startup.** The deploy hook restarts the gateway after copying a renewed certificate; without the hook, the gateway serves the old one until it expires.
- **The private key must be readable by the container's user** (1654 in Aspire's YARP image). The deploy hook installs `privkey.pem` with mode `0600` owned by that uid; a key owned by root stops Kestrel from starting.
- **The static site's endpoint needs `http` as its scheme.** `PublishAsStaticWebsite` declares it as `tcp`, and the gateway's routes then fail to resolve it ("Cannot find a http or https endpoint"); the AppHost sets the scheme.
- **The image is a preview.** Aspire picks the YARP image (`mcr.microsoft.com/dotnet/nightly/yarp`, a `-preview` tag); a new Aspire version can change it.
- **HSTS is sticky.** Browsers remember it for `max-age`, so add `includeSubDomains` only once every subdomain serves HTTPS.
- **DNS must point at this server** before certbot can validate the domain. Check with `dig +short cartly.andremelo.me`.

## Further reading
- [YARP overview](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview), its [transforms](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/transforms) and [route matching](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/config-files)
- [Aspire YARP integration](https://learn.microsoft.com/dotnet/aspire/proxies/yarp-integration)
- [Kestrel HTTPS endpoints](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/endpoints)
- [Certbot's standalone mode](https://eff-certbot.readthedocs.io/en/stable/using.html#standalone)
- [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)
