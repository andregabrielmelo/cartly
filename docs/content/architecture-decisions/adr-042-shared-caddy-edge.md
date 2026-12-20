---
title: "ADR 042: The gateway sits behind a Caddy the server shares"
weight: 420
---

# ADR 042: The gateway sits behind a Caddy the server shares

## Status
Superseded by [ADR 043]({{< relref "architecture-decisions/adr-043-shared-nginx-edge" >}}). Decided on 2026-12-14. Amends [ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}) (the edge: TLS and the public ports move from the gateway to a Caddy the server shares with other sites; certbot goes).

## Context
Under ADR 033 Cartly's YARP gateway was the server's edge: it held ports 443 on every interface, with a Let's Encrypt certificate that certbot, in standalone mode on port 80, renewed and a deploy hook copied into the gateway's bind mount. That works while Cartly is the server's only site.

The server now also hosts the owner's portfolio (`andremelo.me`, `www.andremelo.me`). Only one process can own ports 80 and 443, so the sites need one edge in front of all of them that picks the site by host name and gets each one's certificate.

Alternatives considered:
- **Cartly's gateway as everyone's edge.** It would have to route and hold certificates for sites that aren't Cartly's, in Cartly's AppHost, and a Cartly release could take the portfolio down.
- **nginx on the server, with certbot.** Works, but the certificates still need certbot, its renewal hooks and reloads, per site.
- **Traefik with Docker labels.** Finds the sites by itself, but reads the Docker socket, which is as good as root, and its configuration would spread over every site's Compose file.

## Decision
**A Caddy on the server is the edge for every site on it, and Cartly's gateway is one of its upstreams.**
- **Caddy** runs on its own, with Docker Compose and `network_mode: host`, in `/home/deploy/caddy`. It owns ports 80 and 443, gets and renews Let's Encrypt certificates for every host name in its Caddyfile by itself, redirects HTTP to HTTPS, and proxies each host name to a port on `127.0.0.1`. Its files live in the portfolio's repository ([`deploy/caddy/` and `deploy/README.md`](https://github.com/andregabrielmelo/portfolio/tree/main/deploy)), since the portfolio is the server's main site; Cartly's entry is `cartly.andremelo.me { reverse_proxy 127.0.0.1:8080 }`. It sets no headers for Cartly.
- **The gateway** serves plain HTTP, YARP's own port 5000, published as `127.0.0.1:8080` only (`PublishOnLoopback`). It keeps the routes, the SPA fallback and the security headers, HSTS included, so they stay declared in the AppHost next to the services they're about. No certificate, no bind mount, no `Deployment:CertificateDirectory`.
- **Forwarded headers:** Caddy replaces any `X-Forwarded-For` a client sent with the client's address, and sends `X-Forwarded-Proto: https`. It reaches the gateway through Docker's port mapping, so the gateway's peer is the Compose network's gateway address, inside `COMPOSE_SUBNET`. The gateway appends its peer and scheme to those headers (`ForwardedTransformActions.Append`, where it used to `Set` them), and the API, which already trusts only `COMPOSE_SUBNET`, walks back through every trusted hop (`ForwardLimit = null`) to the client and `https`. The walk stops at the first address outside the subnet, so nothing a client wrote is read.

The stock YARP image can't trust a single network itself: `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is its only switch, and it trusts every peer. Appending at the gateway and deciding at the API keeps the one decision about whom to trust in the API's settings.

## Consequences
- Any number of sites share the server, each with its own certificate and no certbot, hooks or certificate files to copy. Cartly's Compose file has no TLS in it at all.
- The server runs Docker Compose and Caddy, and Caddy belongs to another repository: Cartly's deployment needs it running, and a Caddy outage takes every site down.
- Nothing of Cartly's is published on a public address: `127.0.0.1:8080` for the gateway and, as before, the dashboard's port. Port 8080 on the host's loopback is now Cartly's.
- Anything on the host can reach the gateway on `127.0.0.1:8080` and claim any client address, since its connections arrive from the trusted subnet. That's the same trust as anything on the host already has.
- A request that bypasses Caddy (`curl http://127.0.0.1:8080` on the server) reaches the API as plain HTTP from the subnet's gateway address, so antiforgery won't issue tokens to it; check the deployment through Caddy.
- The move changes the published Compose file, which `deploy/server/deploy.sh` refuses, so it's deployed by hand once ([Deploying]({{< relref "guides/deploying#moving-behind-the-shared-caddy" >}})).
