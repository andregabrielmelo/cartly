---
title: "Gateway (YARP)"
weight: 45
---

# Gateway (YARP)

## Overview
`Cartly.Gateway` is the production edge: a small ASP.NET Core app using [YARP](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview) (Yet Another Reverse Proxy). In the Compose deployment it is the only service the internet reaches, on ports 80 and 443. It:
- terminates TLS;
- sends the security headers;
- serves the Angular build;
- passes `/api` to the API.

It isn't part of local development. There, the Angular dev server proxies `/api` to the API (`frontend/proxy.conf.mjs`), and Aspire starts everything else.

## Why Cartly uses it
Aspire publishes the app as a Docker Compose file (ADR 002), but the Compose file doesn't provide the edge a public site needs. Cartly's edge has to give:
- **TLS** with a Let's Encrypt certificate.
- **One origin** for the app and `/api`. The API has no CORS, and its cookies are SameSite=Strict ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})).
- **The SPA fallback,** and **the security headers** the API leaves to its host ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})).

Being a .NET project means its configuration is code. It is tested (`backend/tests/Cartly.GatewayTests`), and it ships and rolls back with its image. Aspire's YARP container and nginx were both considered ([ADR 033]({{< relref "architecture-decisions/adr-033-yarp-gateway-at-the-edge" >}})).

## Configuration
- **The project:** `backend/src/Cartly.Gateway`. It references only `Cartly.ServiceDefaults`, for telemetry and service discovery.
- **The AppHost** adds it in publish mode only:
  - it copies the Angular build into its `wwwroot` (`PublishWithContainerFiles`);
  - it references the API's `http` endpoint, so `http://web` resolves;
  - it publishes it as the edge (`PublishAsEdge` in `backend/src/Cartly.AppHost/AppHostExtensions.cs`).
- **Environment** (set by `PublishAsEdge`):

  | Variable | Value |
  |---|---|
  | `Kestrel__Endpoints__Http__Url` | `http://+:8080` |
  | `Kestrel__Endpoints__Https__Url` | `https://+:8443` |
  | `Kestrel__Endpoints__Https__Certificate__Path` | `/certs/fullchain.pem` |
  | `Kestrel__Endpoints__Https__Certificate__KeyPath` | `/certs/privkey.pem` |
  | `Gateway__AcmeChallengePath` | `/acme/.well-known/acme-challenge` |

- **`.env`:**
  - `GATEWAY_IMAGE`;
  - `GATEWAY_CERTS_DIR`, mounted at `/certs`;
  - `GATEWAY_ACME_DIR`, certbot's webroot, mounted at `/acme`.
- **The certificate:** certbot on the host, in webroot mode. Its deploy hook, `deploy/server/cartly-cert-hook.sh`, copies the renewed files for the container's user and restarts the gateway ([Deploying, step 9]({{< relref "guides/deploying#9-the-certificate" >}})).

## Usage in Cartly

### The pipeline
In order: ACME challenges (before the redirect, since Let's Encrypt asks over HTTP), the HTTPS redirect, the headers, compression, the app's files, then the endpoints:

`backend/src/Cartly.Gateway/Program.cs`:
```csharp
app.UseHttpsRedirection();
app.UseMiddleware<EdgeHeadersMiddleware>();
app.UseResponseCompression();
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = StaticFileCachePolicy.Apply });
// ...
app.UseRouting();
// ...
app.Map("/api/_test_url_cache_/{**rest}", () => Results.NotFound());
app.MapReverseProxy();
// ...
app.MapFallbackToFile(
    "index.html",
    new StaticFileOptions { OnPrepareResponse = StaticFileCachePolicy.Apply }
);
```

`MapFallbackToFile` only matches paths without a file extension, so `/lists/abc` gets `index.html` and `/missing.js` stays a 404.

### Routing `/api`
YARP's route and cluster live in `appsettings.json`. The prefix is stripped and sent back as `X-Forwarded-Prefix`, which the API turns into its `PathBase`, so the API reference links under `/api`:

`backend/src/Cartly.Gateway/appsettings.json`:
```json
"Match": { "Path": "/api/{**catch-all}" },
"Transforms": [
  { "PathRemovePrefix": "/api" },
  { "RequestHeaderOriginalHost": "true" },
  { "X-Forwarded": "Set", "Prefix": "Off" },
  { "RequestHeader": "X-Forwarded-Prefix", "Set": "/api" }
]
```

- **`X-Forwarded-For` and `X-Forwarded-Proto`** are YARP's, with `Set`, so a client's own `X-Forwarded-For` is replaced by its real address.
- **YARP's own prefix transform** would send the gateway's `PathBase`, which is empty, so it's off.
- **The API trusts these headers** only from `COMPOSE_SUBNET` (`ForwardedHeaders__KnownNetworks__0`), the network the gateway connects from.

### Security headers
`EdgeHeadersMiddleware` sets them in `Response.OnStarting`, after YARP has copied the API's, so the gateway's always win: the API's own HSTS and Kestrel's `Server` header never reach the browser.
- **The app's CSP** is the one the Angular dev server sends (`frontend/angular.json`), without its live-reload sources.
- **Under `/api/scalar`,** Scalar's page runs an inline script, so it gets its own CSP.
- **HSTS** is `max-age=31536000; includeSubDomains`. On `cartly.andremelo.me` that covers `*.cartly.andremelo.me` only, never the parent domain. There's no `preload`.

### TLS
`TlsConfiguration` allows TLS 1.2 and 1.3 only. On Linux, the container, it also limits ciphers to ECDHE with AEAD (Mozilla's "intermediate" list without DHE), plus TLS 1.3's three suites, which a Linux `CipherSuitesPolicy` must list too:

`backend/src/Cartly.Gateway/TlsConfiguration.cs`:
```csharp
https.SslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;
if (OperatingSystem.IsLinux())
```

### Compression and caching
Response compression is on for HTTPS too. Compressing the API's JSON is safe from BREACH: the session cookie is SameSite=Strict, so another site can't make the browser fetch a signed-in response to measure.

Angular names its bundles after their content hash, so they never change under their name:

`backend/src/Cartly.Gateway/StaticFileCachePolicy.cs`:
```csharp
[GeneratedRegex(@"^/(main|chunk|polyfills|styles)-[A-Za-z0-9_-]{8}\.(js|css)$")]
```

They get `public, max-age=31536000, immutable`. Everything else of the app gets `no-cache`: `index.html`, the app's routes, `favicon.svg` and `theme-init.js`. So a deploy shows at once.

## Project conventions
- **Every behavior has a test** in `Cartly.GatewayTests`. A stand-in API on loopback echoes what it receives and sends the headers the gateway must replace.
- **Headers are set only in `EdgeHeadersMiddleware`,** never per route, so no response misses one.
- **New public routes** under `/api` need nothing in the gateway. A route that must not be public is refused by the API itself; `/_test_url_cache_` is the one exception, until FastEndpoints stops mapping it.
- **Codes and tokens go in link fragments** (`/invite#t=…`, `/auth/reset-password#email=…&code=…`), which browsers never send.

## Gotchas and limitations
- **Routing must come after the file middleware.** WebApplication adds `UseRouting` at the start of the pipeline unless it's called. The fallback then matches an extensionless ACME token before the challenge files are served, and static files skip a request that already has an endpoint. `app.UseRouting()` sits after `UseStaticFiles` for this.
- **The Angular output folder.** A JavaScript app's container files default to `/app/dist`, which would put the app under `wwwroot/frontend/browser`. The AppHost points them at `/app/dist/frontend/browser`.
- **Renewing the certificate restarts the gateway.** Kestrel reads it only at start, which costs a few seconds every two to three months.
- **The gateway can't read certbot's files directly.** They're root's, and the container runs as uid 1654. The hook copies them.
- **Client addresses over IPv6.** Docker's port mapping keeps the client's IPv4 address. A connection through Docker's userland proxy (IPv6 to the IPv4-only Compose network) arrives from the network's gateway instead, so those clients share one rate-limit partition. Check it after deploying (Deploying, step 11), and enable IPv6 on the Compose network if it happens.
- **A new kind of hashed file** (fonts, `media/`) stays `no-cache` until the regex lists it.
- **TLS versions and ciphers can't be tested in memory.** `TestServer` has no TLS. Check them with `openssl s_client` on the server (Deploying, step 11).

## Further reading
- [YARP documentation](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/yarp-overview): routes, clusters and [transforms](https://learn.microsoft.com/aspnet/core/fundamentals/servers/yarp/transforms)
- [Configure endpoints for Kestrel](https://learn.microsoft.com/aspnet/core/fundamentals/servers/kestrel/endpoints): certificates from PEM files
- [Response compression](https://learn.microsoft.com/aspnet/core/performance/response-compression), and its notes on BREACH
- [Certbot's webroot plugin](https://eff-certbot.readthedocs.io/en/stable/using.html#webroot) and [`certbot reconfigure`](https://eff-certbot.readthedocs.io/en/stable/using.html#modifying-the-renewal-configuration-of-existing-certificates)
- [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)
