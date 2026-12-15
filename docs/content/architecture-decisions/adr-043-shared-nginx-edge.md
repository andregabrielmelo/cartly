---
title: "ADR 043: The server's shared edge is nginx"
weight: 430
---

# ADR 043: The server's shared edge is nginx

## Status
Accepted. Decided on 2026-12-15. Supersedes [ADR 042]({{< relref "architecture-decisions/adr-042-shared-caddy-edge" >}}) (a shared Caddy), which was never deployed. Amends [ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}}) (the edge: TLS and the public ports move from the gateway to an nginx the server shares with other sites).

## Context
The server hosts several projects, on the same domain or on different ones, and only one process can own ports 80 and 443. ADR 042 settled the shape: one reverse proxy shared by every site picks the site by host name and terminates TLS, and each project publishes one port on `127.0.0.1`. It chose Caddy for that proxy. Before the move was deployed, the owner chose nginx instead.

ADR 033 dropped nginx for two reasons, and neither applies now: its site file had to track the ports of several containers, and every container needed a host port. With the gateway in the Compose file, Cartly publishes one fixed port, and its routes and headers stay in the AppHost, so its nginx site only terminates TLS and forwards.

Alternatives considered:
- **Caddy** (ADR 042). Gets and renews certificates by itself and needs two lines per site. nginx needs certbot beside it and a longer site file.
- **One proxy per project.** Only one of them could own 80 and 443, so the others would still need a shared one in front.
- **nginx in place of the gateway too,** proxying straight to `web` and `angular`. One proxy less, but Cartly's routes, SPA fallback and security headers would move out of the AppHost into a file on the server, and both containers would need a host port again.
- **nginx in a container, on a Docker network shared with every project.** The projects could then reach each other's containers, and service names could clash (`web` is a common one).

## Decision
**One nginx, installed on the server itself, is the edge for every site on it, and Cartly's gateway is one of its upstreams.**
- **nginx** owns ports 80 and 443. It comes from a package (1.25.1 or later, for `http2 on`), not a container. Each host name has one file in `/etc/nginx/sites-available`, which terminates TLS and proxies to a port on `127.0.0.1`. A default site redirects all HTTP to HTTPS and refuses TLS for host names no site claims.
- **certbot** gets a Let's Encrypt certificate per site with its nginx plugin (`certbot certonly --nginx`). Its timer renews them and reloads nginx.
- **The files are examples in this repository,** [`deploy/nginx/`](https://github.com/andregabrielmelo/cartly/tree/main/deploy/nginx): the default site, Cartly's site, and how to install them and add another project's.
- **The gateway stays as ADR 042 left it:** plain HTTP, published as `127.0.0.1:8080` only (`PublishOnLoopback`), with the routes, the SPA fallback and the security headers, HSTS included. nginx adds no headers to Cartly's responses.
- **Forwarded headers:** nginx overwrites `X-Forwarded-For` with the client's address and sends `X-Forwarded-Proto: https`. It reaches the gateway through Docker's port mapping, so the gateway's peer is the Compose network's gateway address, inside `COMPOSE_SUBNET`. The gateway appends its peer and scheme (`ForwardedTransformActions.Append`), and the API, which trusts only `COMPOSE_SUBNET`, walks back through every trusted hop (`ForwardLimit = null`) to the client. The walk stops at the first address outside the subnet, so nothing a client wrote is read.

## Consequences
- Any number of projects share the server and deploy independently. A new one needs a DNS record, a free loopback port, a certificate and a site file.
- The published Compose file is the one ADR 042 led to, so only the server's setup and the documentation change.
- Certificates need certbot: one command per site, before its site file is enabled, since `nginx -t` fails while the certificate's files are missing. A renewal that fails goes unnoticed until the certificate expires, unless something watches it.
- nginx is a single point of failure for every site. `nginx -t` before each reload, and a reload that keeps the old configuration when the new one is invalid, limit that.
- The server's copies of the site files are installed by hand, so a change in the repository needs copying.
- Anything on the host can reach the gateway on `127.0.0.1:8080` and claim any client address, since its connections arrive from the trusted subnet. That's the same trust as anything on the host already has.
- A request that bypasses nginx (`curl http://127.0.0.1:8080` on the server) reaches the API as plain HTTP, so antiforgery won't issue tokens to it; check the deployment through nginx.
- The move from the gateway's own TLS changes the published Compose file, which `deploy/server/deploy.sh` refuses, so it's deployed by hand once ([Deploying]({{< relref "guides/deploying#moving-behind-the-shared-nginx" >}})).
