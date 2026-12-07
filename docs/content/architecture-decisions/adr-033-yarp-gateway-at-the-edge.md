---
title: "ADR 033: A YARP gateway at the edge"
weight: 330
---

# ADR 033: A YARP gateway at the edge

## Status
Accepted. Replaces the host's nginx, which the deployment guide described until this decision.

## Context
The Compose deployment (ADR 002) needs an edge in front of it:
- TLS with a Let's Encrypt certificate;
- one origin for the app and `/api`, since the session cookie is SameSite=Strict and the API has no CORS (ADR 015);
- the security headers the API leaves to its host (ADR 014), with a looser CSP for the API reference;
- the SPA fallback: `index.html` for the app's routes, a real 404 for a missing file;
- compression and cache headers;
- blocking FastEndpoints' anonymous route listing (ADR 012).

That edge was nginx, installed on the server, with a site file copied there and reloaded by hand. Its configuration wasn't part of a release:
- **It didn't ship or roll back with the images,** so a change to routes or headers was a separate manual step on the server.
- **It wasn't tested.** Each mistake was found on the live server: a location's `add_header` dropping every other header, `ssl_protocols` adding to Ubuntu's list instead of replacing it, a regex brace ending a block.
- **It was another language and toolchain** in a .NET and Angular repository.

Alternatives considered:
- **Aspire's YARP container** (`AddYarp`, `PublishWithStaticFiles`). It is configured in C# in the AppHost, but:
  - it runs a nightly image;
  - its static files have no SPA fallback (Aspire's static-site container, the same image, answers 404 for `/lists/…`);
  - it has no documented way to use a production certificate;
  - it can't set cache headers per file.
- **nginx in a container,** built from the repository and pushed with the images. It ships and rolls back the configuration, but stays untested, in its own language, with the same pitfalls.

## Decision
**The edge is `Cartly.Gateway`: a small ASP.NET Core project with `Yarp.ReverseProxy`, built, pushed and rolled back like `web`.**
- **It serves the Angular build itself.** The AppHost copies the `ng build` output into the gateway image's `wwwroot` (`PublishWithContainerFiles`). `MapFallbackToFile("index.html")` serves the app's routes, and its `nonfile` constraint keeps a missing file a 404. There is no `angular` container.
- **`/api` goes to `web` through YARP,** configured in the gateway's `appsettings.json`.
  - The prefix is stripped, and `X-Forwarded-Prefix: /api` is sent in its place.
  - The original `Host` is kept.
  - `X-Forwarded-For` and `X-Forwarded-Proto` are set, overwriting a client's own.
  - `http://web` is resolved by Aspire's service discovery.
  - `/api/_test_url_cache_` answers 404.
- **Headers are set in one place.** `EdgeHeadersMiddleware` sets them just before each response starts, after YARP has copied the API's, so they always win:
  - the app's CSP, or Scalar's under `/api/scalar`;
  - `nosniff`, `Referrer-Policy` and `X-Frame-Options`;
  - HSTS with `includeSubDomains`, which covers only the host's own subdomains.

  It also drops `Server`.
- **Compression and caching.** Brotli and gzip are on for HTTPS too. That is safe from BREACH here: the session cookie is SameSite=Strict, so no other site can make the browser fetch a signed-in response to measure. Angular's hashed bundles are `immutable` for a year, and everything else is `no-cache` (`StaticFileCachePolicy`).
- **TLS is Kestrel's.**
  - Only TLS 1.2 and 1.3, with forward-secret AEAD ciphers on Linux (`TlsConfiguration`).
  - The certificate comes from PEM files mounted read-only: certbot on the host renews it in webroot mode, and the gateway answers the challenges at `/.well-known/acme-challenge/` before redirecting HTTP to HTTPS.
  - certbot's deploy hook (`deploy/server/cartly-cert-hook.sh`) copies the certificate for the container's non-root user and restarts the gateway.
- **The AppHost publishes it as the edge** (`PublishAsEdge`): ports 80 and 443 on every interface, mapped to 8080 and 8443 in the container. It removes Aspire's `ASPNETCORE_FORWARDEDHEADERS_ENABLED`, which would make the gateway trust a client's `X-Forwarded-For`. `web` is no longer published on the host at all.
- **It only exists in publish mode.** Locally, `ng serve`'s proxy plays its part (ADR 016).

## Consequences
- **A release ships the edge too.** Routes, headers and TLS settings roll back with `GATEWAY_IMAGE`, and `Cartly.GatewayTests` checks them against a stand-in API.
- **The server needs less.** It runs Docker Compose and certbot. nginx and its site file are gone.
- **Renewing restarts the gateway.** Kestrel reads the certificate only at start, so every two to three months the site is down for a few seconds. Reloading the certificate without a restart would need a certificate selector watching the files, which isn't worth it at this traffic.
- **The first certificate comes before the first start.** `certbot --standalone` gets it while nothing listens on port 80, then `certbot reconfigure` switches it to webroot (Deploying, steps 9 and 10).
- **Client addresses go through Docker's port mapping.** Over IPv4, Docker's NAT keeps the client's address. A connection Docker's userland proxy handles (IPv6 to the IPv4-only Compose network) reaches the gateway from the network's gateway address instead, and every such client shares one rate-limit partition. Check it after deploying. If it happens, enable IPv6 on the Compose network.
- **The gateway is the one public process,** so its dependencies (YARP, ASP.NET Core) are now edge security. Dependabot covers them with the rest of the backend.
