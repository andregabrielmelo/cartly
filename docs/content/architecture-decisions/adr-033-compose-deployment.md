---
title: "ADR 033: Production is an Aspire-published Docker Compose file behind a YARP gateway"
weight: 330
---

# ADR 033: Production is an Aspire-published Docker Compose file behind a YARP gateway

## Status
Accepted. Recorded after the fact; the decision took its current form on 2026-12-07. Supersedes in part [ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}}), which used Aspire for local orchestration only. Amended by [ADR 043]({{< relref "architecture-decisions/adr-043-shared-nginx-edge" >}}) (the edge: an nginx the server shares terminates TLS and owns ports 80 and 443; the gateway serves HTTP on loopback) and [ADR 050]({{< relref "architecture-decisions/adr-050-azure-container-apps" >}}) (Azure Container Apps as a second target).

## Context
ADR 002 adopted Aspire for running Cartly locally and left production to "however you'd normally deploy". Cartly then went live, on one server, and needed a deployment that:
- runs the same services, wired the same way, as development, so the two can't drift;
- keeps secrets out of the repository and the images;
- can be rolled back to a known release;
- exposes as little as possible: one public port, TLS, the security headers the API leaves to its host ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})), and one origin for the app and `/api` ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})).

Aspire 17 publishes an app model to Docker Compose and pushes images to a registry. The edge went through three versions: Caddy in the Compose file, then nginx on the server with every container published on loopback, and finally Aspire's YARP container.

Alternatives considered:
- **Hand-written Compose file or Kubernetes manifests.** A second description of the topology, to keep in step with `AppHost.cs` by hand.
- **A platform service** (Azure Container Apps, which Aspire also publishes to). More moving parts and cost than one small app needs.
- **nginx on the host.** Worked, but its site file had to track `.env`'s ports by hand, and every container needed a host port.

## Decision
**`AppHost.cs` describes production too.** `AddDockerComposeEnvironment("compose")` makes `aspire publish` write a Compose file and `.env` files, and what differs between running and publishing is chosen by `builder.ExecutionContext.IsRunMode`, inline or in `AppHost/Extensions/`.
- **Images:** `aspire do push` builds `web`, `migrations` and `angular` and pushes them to the registry in the `registry-endpoint`/`registry-repository` parameters, tagged with `Deployment:ImageTag`, the commit SHA, which publish mode requires. `publish.yml` does this on every push to `main` and uploads the Compose file as an artifact.
- **The app:** `angular` is the `ng build` output in Aspire's static-site container.
- **The edge:** `gateway` is Aspire's YARP container, the only service with a host port (443). It terminates TLS with a Let's Encrypt certificate that certbot renews on the server, routes `/api` (stripped, with `X-Forwarded-*` set) to `web` and everything else to `angular` with the SPA fallback, and sets the security headers on every route.
- **Settings:** only what depends on the deployment is a parameter (the mail server, `webapp-url`, the registry), and secrets (`jwt-signing-key`, `mailserver-password`, the generated database and Redis passwords) go into `.env`, never into the repository or an image.
- **The server** runs only Docker Compose and certbot. Deploying a release is `deploy/server/deploy.sh <sha>`, which `publish.yml`'s `Deploy` job runs over SSH with a key that can run nothing else; a topology change still means copying the Compose file and setting `.env` by hand ([Deploying]({{< relref "guides/deploying#automatic-deploys" >}})).

## Consequences
- One topology for development and production; a new service or setting is added once.
- A release is an image tag, so rolling back is pointing the Compose file at the previous SHA.
- The gateway is declared next to the services it routes to and finds them by name, so no host ports need keeping in step.
- Aspire's Compose publisher and registry APIs are new and partly experimental (suppressed diagnostics), and an Aspire upgrade can change the published file; review its diff.
- The Aspire dashboard is published on a host port Docker picks, so the hosting provider's firewall must keep it private; it's reached through an SSH tunnel.
- Open items, tracked in `TODO.md` and [The gateway]({{< relref "stack/gateway" >}}): the API doesn't trust the gateway's forwarded headers yet, and Scalar's page needs a route with its own CSP.
