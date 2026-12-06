---
title: "Deploying to production"
weight: 40
---

# Deploying to production

The AppHost runs everything locally ([ADR 002]({{< relref "architecture-decisions/adr-002-aspire-orchestration" >}})); it isn't how you run in production. This guide covers what a production host needs, whichever platform you choose (a VM with a reverse proxy, containers behind an ingress, a PaaS). The short rules live in [Best practices: Production deployment]({{< relref "best-practices#production-deployment" >}}); this page is the step-by-step version.

## The shape

```
                   Browser
                      │  HTTPS, one origin: https://app.example.com
                      ▼
          Reverse proxy / ingress  ── terminates TLS, sets the security headers
             │                 │
     /  (everything else)    /api/*  (strip /api)
             │                 │
             ▼                 ▼
   Angular build (static)   ASP.NET Core API (Cartly.Web)
                               │
             ┌─────────────────┼──────────────┬──────────────────┐
             ▼                 ▼              ▼                  ▼
         PostgreSQL       Redis              SMTP relay    OpenTelemetry collector
     (data + Data         (HybridCache L2)                 (logs, traces, metrics)
      Protection keys)
```

The SPA and the API share **one origin**. The session cookie is `SameSite=Strict` and the API has no CORS, so the browser must see `/api` on the same scheme, host and port as the app. The proxy strips `/api` before forwarding, exactly as the Angular dev server's proxy does (`frontend/proxy.conf.mjs`). The [best practices]({{< relref "best-practices#production-deployment" >}}) describe the same-site alternative (`app.` and `api.` subdomains) and why fully cross-site isn't supported.

## With Docker Compose, from the AppHost

The AppHost writes this shape as a Docker Compose deployment. Aspire runs only where you build (your machine or CI): it builds the images, pushes them to a container registry and writes the Compose file. The server runs nothing but Docker Compose and nginx.

```
            Internet ── 443 ──▶ nginx (on the host: TLS, headers, routes)
                                  │                         │
                 127.0.0.1:$ANGULAR_HOST_PORT    127.0.0.1:$WEB_HOST_PORT
                                  ▼                         ▼
                      angular (static site)          web (the API)
                                                            │
                     Compose network ($COMPOSE_SUBNET): postgres, cache,
                     and migrations, which runs to completion before web starts
     127.0.0.1:$DASHBOARD_HOST_PORT: the Aspire dashboard, through an SSH tunnel
```

**Services:**
- **`web`:** the API, from .NET's container publishing.
- **`migrations`:** `Cartly.MigrationService`, which applies the EF Core migrations and exits. `web` waits for it to exit successfully (`depends_on: condition: service_completed_successfully`), so the API never starts on an old schema (section 4).
- **`angular`:** the `ng build` output in Aspire's static-site container (YARP). It serves files and `index.html` at `/`, but answers 404 for Angular's routes (`/lists/…`), so nginx falls back to `index.html` for them (below).
- **`postgres` and `cache`:** internal to the Compose network, with generated passwords.
- **`compose-dashboard`:** the Aspire dashboard, which receives the services' telemetry.

**Ports:** every published port is bound to `127.0.0.1`, at a port the deployment chooses in `.env`. Docker's published ports bypass the host's firewall, so nothing else is published.

### Release (where you build)

```bash
docker login ghcr.io                                         # or your registry
Deployment__ImageTag=$(git rev-parse --short HEAD) aspire do push   # builds and pushes web, migrations and angular
Deployment__ImageTag=$(git rev-parse --short HEAD) aspire publish -o deploy
```

- `aspire do push` asks for `registry-endpoint` (such as `ghcr.io` or `docker.io`) and `registry-repository` (such as `<owner>/cartly`). It tags the three images with `Deployment__ImageTag`, which publishing requires (it stops without one): a tag per commit is what makes a rollback possible.
- `aspire publish -o deploy` writes `deploy/docker-compose.yaml` and `deploy/.env`. Never commit them (the default output folder, `aspire-output/`, is gitignored); `.env` holds the secrets.
- The Angular image is built on `node:24-slim`: the lock file is npm 12's, which the npm 10 in Aspire's default `node:22` image refuses.

### `.env`

| Variable | Notes |
|---|---|
| `WEB_IMAGE`, `MIGRATIONS_IMAGE`, `ANGULAR_IMAGE` | The pushed images, with their tag. |
| `WEB_HOST_PORT`, `ANGULAR_HOST_PORT` | The loopback ports nginx proxies to, such as `18081` and `18082` (see Ports, below). |
| `DASHBOARD_HOST_PORT` | The dashboard's loopback port, such as `18080` or `18888`. |
| `COMPOSE_SUBNET` | The Compose network's subnet, such as `172.30.0.0/24`. Pick one that overlaps none of the server's networks (`ip route`, `docker network inspect $(docker network ls -q)`). The API trusts `X-Forwarded-For` only from it (`ForwardedHeaders__KnownNetworks__0`): nginx connects through Docker's port mapping, so the API sees it coming from this network's gateway. |
| `WEBAPP_URL` | The app's public address, such as `https://cartly.example.com`, used for the links in emails. |
| `MAILSERVER_HOSTNAME`, `MAILSERVER_PORT`, `MAILSERVER_FROM_ADDRESS`, `MAILSERVER_SECURITY`, `MAILSERVER_USERNAME`, `MAILSERVER_PASSWORD` | The SMTP provider (section 3). With a login, `MAILSERVER_SECURITY` must be `SslOnConnect` or `StartTls`. |
| `JWT_SIGNING_KEY` | `openssl rand -base64 32`. |
| `POSTGRES_PASSWORD`, `CACHE_PASSWORD` | Generated. Keep them: the volumes are initialized with them. |

### Ports

No standard assigns ports that are bound only to loopback. What matters:
- above 1023, so nothing needs root;
- outside Linux's ephemeral range (32768–60999, `cat /proc/sys/net/ipv4/ip_local_port_range`), where outgoing connections take their local ports;
- not used by anything else on the server (`ss -tlnp`);
- stable, and written down in both `.env` and the nginx site, since nginx can't read `.env`.

The project's own server uses:

| Port | Service | Reached |
|---|---|---|
| `127.0.0.1:18080` | `DASHBOARD_HOST_PORT`, the Aspire dashboard | through an SSH tunnel only |
| `127.0.0.1:18081` | `WEB_HOST_PORT`, the API | by nginx, at `/api` |
| `127.0.0.1:18082` | `ANGULAR_HOST_PORT`, the static site | by nginx, everything else |
| `80`, `443` | nginx | the internet |

Setting `DASHBOARD_HOST_PORT=18888`, the dashboard's own port, lets the login link it prints work through `ssh -L 18888:127.0.0.1:18888` as is.

Aspire also sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on .NET services, which would add a second forwarded-headers middleware that trusts every peer. The AppHost removes it from `web`, which keeps its own, trusting only `COMPOSE_SUBNET`.

### The server

- Install Docker Engine (with the Compose plugin) and nginx. No .NET SDK, Node or Aspire CLI.
- Point the domain's DNS (`A`, and `AAAA` with IPv6) at the server, and open only SSH, 80 and 443: `sudo ufw allow OpenSSH && sudo ufw allow 'Nginx Full' && sudo ufw enable`.
- Set `WEBAPP_URL` in `.env` to the public address (`https://cartly.example.com`): the links in emails use it.
- Copy `docker-compose.yaml` and `.env` to a folder of their own (`scp`), then `chmod 600 .env`.
- `docker login <registry>` if the images are private.
- **Start or update:** `docker compose pull && docker compose up -d`. Compose starts `postgres`, runs `migrations` to completion, then starts `web`. If a migration fails, `web` isn't started: read `docker compose logs migrations`.
- **Roll back:** put the previous tag back in `WEB_IMAGE`, `MIGRATIONS_IMAGE` and `ANGULAR_IMAGE`, and `docker compose up -d` again, as long as the schema still suits the older version (section 4: add before you remove).
- **The dashboard:** `ssh -L 18888:127.0.0.1:<DASHBOARD_HOST_PORT> <server>`, then open `http://localhost:18888`. Its login token is in `docker compose logs compose-dashboard`.
- **Check** that nothing listens publicly but nginx: `ss -tlnp` shows the three ports on `127.0.0.1` only.
- Back up the volumes (section 7).

## 1. Build the artifacts

- **The API:** `dotnet publish backend/src/Cartly.Web -c Release -o out/api`, or a container image (`dotnet publish ... /t:PublishContainer`). It listens on HTTP behind the proxy (`ASPNETCORE_URLS=http://+:8080`); the proxy speaks HTTPS to the browser.
- **The SPA:** `npm ci && npm run build` in `frontend/`. Serve `frontend/dist/frontend/browser/` as static files, falling back to `index.html` for client-side routes.
- Build both from the same commit: the Angular types are generated from the API's committed OpenAPI document (`npm run api:generate`).

## 2. Configure the reverse proxy

- **Routes:** `/api/*` goes to the API with the `/api` prefix removed; everything else goes to the static files, with `index.html` for the app's routes.
- **TLS** ends at the proxy. Redirect HTTP to HTTPS there, and send `Strict-Transport-Security`.
- **Forwarded headers:** the proxy sets `X-Forwarded-For` (overwriting whatever the client sent), `X-Forwarded-Proto` and `X-Forwarded-Prefix: /api` (the prefix it strips, which becomes the API's `PathBase`, so the API reference's links stay under `/api`). The API honors them only from the addresses in `ForwardedHeaders__KnownProxies__0`, `__1`, ... or the networks in `ForwardedHeaders__KnownNetworks__0`, ... (CIDRs, as narrow as possible). Without that, every client shares one rate-limit partition, and the API thinks requests arrived over HTTP.
- **Security headers** for both the SPA and `/api`: the CSP from `angular.json` (`frontend/angular.json`, the dev server's `headers`, without the `ws:`/`wss:` the dev server's live reload needs), `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `X-Frame-Options`/`frame-ancestors`. The API sends none of its own except HSTS (`UseHsts`, outside Development), so let the proxy's win.
- **The API reference** is public: the OpenAPI document at `/api/openapi/v1.json` and Scalar's page at `/api/scalar/v1`. Scalar's page runs an inline script, so `/api/scalar/` gets its own CSP with `'unsafe-inline'` for scripts; the app's CSP stays strict.
- **Block `/_test_url_cache_`** at the proxy (FastEndpoints 8.3 maps it anonymously; [ADR 012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}})).

For the Compose deployment above, with nginx on the same host (`/etc/nginx/sites-available/cartly`, certificates from certbot; replace the ports with your `.env`'s). [nginx]({{< relref "stack/nginx" >}}) explains each part and the mistakes this deployment ran into. The project's own deployment uses this file with its domain filled in, `deploy/nginx/cartly.andremelo.me.conf`; a change to one belongs in the other:

```nginx
server {
    listen 80;
    listen [::]:80;
    server_name cartly.example.com;
    return 301 https://$host$request_uri;
}

server {
    listen 443 ssl;
    listen [::]:443 ssl;
    http2 on;
    server_name cartly.example.com;

    ssl_certificate     /etc/letsencrypt/live/cartly.example.com/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/cartly.example.com/privkey.pem;

    # Here only: a location with an add_header of its own would drop all of these.
    add_header Content-Security-Policy "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self'; object-src 'none'; base-uri 'self'; frame-ancestors 'none'" always;
    add_header X-Content-Type-Options "nosniff" always;
    add_header Referrer-Policy "strict-origin-when-cross-origin" always;
    add_header X-Frame-Options "DENY" always;
    # Add includeSubDomains only once every subdomain is HTTPS.
    add_header Strict-Transport-Security "max-age=31536000" always;

    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $remote_addr;   # overwrite: a client can't pick its address
    proxy_set_header X-Forwarded-Proto $scheme;
    # What proxy_pass strips below, as the API's PathBase: the API reference links under /api.
    # Here only, like add_header: a location with a proxy_set_header of its own drops these.
    proxy_set_header X-Forwarded-Prefix /api;

    location = /api {
        return 308 /api/;
    }

    location ^~ /api/_test_url_cache_ {
        return 404;
    }

    # The API reference (Scalar): its page runs an inline script, so it gets its own CSP. With
    # an add_header here, none of the server's apply, so every header is repeated.
    location ^~ /api/scalar/ {
        proxy_pass http://127.0.0.1:18081/scalar/;
        proxy_hide_header Strict-Transport-Security;
        add_header Content-Security-Policy "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; connect-src 'self'; worker-src 'self' blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'" always;
        add_header X-Content-Type-Options "nosniff" always;
        add_header Referrer-Policy "strict-origin-when-cross-origin" always;
        add_header X-Frame-Options "DENY" always;
        add_header Strict-Transport-Security "max-age=31536000" always;
    }

    # The API, /api stripped by proxy_pass's trailing slash. An unknown route stays the API's 404.
    location ^~ /api/ {
        proxy_pass http://127.0.0.1:18081/;
        proxy_hide_header Strict-Transport-Security;   # the API's UseHsts; the header above wins
    }

    # Files (anything with an extension) keep their real status: a missing script is a 404,
    # never index.html.
    location ~* \.[a-z0-9]+$ {
        proxy_pass http://127.0.0.1:18082;
    }

    # The app's routes (/lists/…, /invite): the static site answers 404, so serve index.html.
    location / {
        proxy_pass http://127.0.0.1:18082;
        proxy_intercept_errors on;
        error_page 404 = @spa;
    }

    location @spa {
        rewrite ^ /index.html break;
        proxy_pass http://127.0.0.1:18082;
    }
}
```

Get the certificate before enabling the site, since `nginx -t` fails while its files are missing: `sudo apt install certbot python3-certbot-nginx`, then `sudo certbot certonly --nginx -d cartly.example.com`. Certbot's nginx authenticator answers its own challenge on port 80, so the site needs no `.well-known` location, and its timer renews the certificate and reloads nginx (`sudo certbot renew --dry-run` checks it).

Then `nginx -t && systemctl reload nginx`. Check it from outside:
- `https://cartly.example.com/lists/x` returns the app, and `/missing.js` a 404;
- `/api/auth/antiforgery-token` returns 204 with its cookies, and `/api/nonexistent` the API's 404;
- the API's and the dashboard's ports don't answer from another machine.

## 3. Settings and secrets

Everything is an environment variable (`Section__Key`); `appsettings.json` only holds log levels. Required settings are validated at startup, so a missing one stops the API with the setting's name in the error.

| Setting | Required | Notes |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | yes | `Production`. Never `Development`: it seeds demo accounts and maps the health probes and API reference without protection. |
| `ConnectionStrings__cartly` | yes | Postgres. A secret: keep it in your platform's secret store, not in an image or a file in the repository. |
| `ConnectionStrings__cache` | yes | Redis for HybridCache's L2, shared by every instance. The API doesn't start without it; while Redis is down, reads fall back to each instance's memory and writes that invalidate entries answer 500 ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})). |
| `Mailserver__Hostname`, `Mailserver__Port`, `Mailserver__FromAddress`, `Mailserver__Security`, `Mailserver__Username`, `Mailserver__Password` | yes (the login: both or neither) | The SMTP provider. `Security` is MailKit's `SecureSocketOptions` (`Auto` by default). With a user name and password the sender logs in, and only ever over TLS: startup fails unless `Security` is `SslOnConnect` (port 465, TLS from the first byte) or `StartTls` (port 587, STARTTLS required). Without them it connects without a login, as to Mailpit. For Resend: `smtp.resend.com`, port `465`, `Security` `SslOnConnect`, user name `resend`, an API key as the password (a secret), and a `FromAddress` on a domain you've verified in Resend (with its SPF and DKIM records), such as `no-reply@example.com`. |
| `WebApp__Url` | yes | The public URL of the app (`https://app.example.com`). Confirmation, reset and list invitation links open it. |
| `Authentication__Jwt__SigningKey` | yes | Signs the bearer tokens of `POST /auth/token` ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})). At least 32 random bytes (`openssl rand -base64 32`), the same on every instance. A secret: anyone holding it can sign a token for any user. Rotating it invalidates every token. |
| `Authentication__Jwt__TokenLifetimeMinutes` | no | 15 by default. Tokens can't be revoked before they expire, so keep it short. |
| `ForwardedHeaders__KnownProxies__0`, ... | behind a proxy | The proxy's addresses. |
| `ForwardedHeaders__KnownNetworks__0`, ... | behind a proxy | Networks (CIDRs) the proxy connects from, when its address isn't fixed; the Compose deployment sets the first to `COMPOSE_SUBNET`. |
| `RateLimiting__*` | no | Defaults: 600/min per user, 120/min per address, 5/min on the account endpoints, 20/min per user on invitations (`RateLimiting__InvitationPermitLimit`). They count per instance. |
| `Caching__Expiration`, `Caching__LocalExpiration`, `Caching__Profiles__{Name}__*` | no | Cache lifetimes ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})). |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | no | Sends logs, traces and metrics to an OpenTelemetry collector (`ServiceDefaults`). |
| `Database__ApplyMigrationsOnStartup` | no | Makes the API migrate on startup. Leave it off in production: the `migrations` service does it (next step). |

## 4. Migrate the database

Migrations are applied by a **separate step that finishes before the new API version starts**, never by the API itself:

- **With Docker Compose and Aspire** (above), that step is the `migrations` service, `Cartly.MigrationService`: a worker that runs `MigrateAsync` through the retrying execution strategy (which also waits out a Postgres that is still starting), then exits, with a non-zero code on failure. The AppHost declares `api.WaitForCompletion(migrations)`, which locally holds the API back until it has finished and in the Compose file becomes `web`'s `depends_on: migrations: condition: service_completed_successfully`. It uses the API's own connection string and `AddApplicationDatabase` (Infrastructure), so it builds the same model. It never seeds.
- **Elsewhere,** a migration bundle, built with the release:
  ```bash
  dotnet ef migrations bundle --project backend/src/Cartly.Infrastructure \
    --startup-project backend/src/Cartly.Web -o out/migrate --self-contained
  ```
  Run `out/migrate --connection "<connection string>"` from your pipeline.
- Or an idempotent SQL script for a DBA to review and apply: `dotnet ef migrations script --idempotent ...`.

Write migrations so the previous API version still works against the new schema (add before you remove), because old and new instances overlap during a rolling deployment. Seed data never runs outside Development.

## 5. Health probes

The probes (`/alive`, `/health`) are mapped only in Development. To use them for your platform's liveness and readiness checks, map them in production on purpose: mark them `AllowAnonymous()`, add them to `EndpointAuthorization`'s anonymous routes, and keep them on an internal port or path that the proxy doesn't expose ([Best practices: Health checks]({{< relref "best-practices#health-checks" >}})). Redis has no health check: it's optional, and the API keeps serving reads without it.

## 6. Observe it

- **Logs** go to the console (Serilog) and, with `OTEL_EXPORTER_OTLP_ENDPOINT`, to your collector. Nothing is redacted, which is why the code never logs request or response contents.
- **Traces and metrics** (ASP.NET Core, HttpClient, EF Core, Npgsql, runtime) go to the same collector.
- **Per user:** a signed-in request's trace carries a `user.id` tag, and its logs a `UserId` property (`UserContextEnrichmentMiddleware`), so you can follow one user's requests. It's the profile id, not the email or the name.

## 7. Back up

- **Postgres** holds everything that matters: profiles, accounts, and the `data_protection_keys` table. Back it up on a schedule (`pg_dump`, or your provider's point-in-time recovery) and test a restore.
- **The Data Protection keys** protect session cookies and the emailed codes. Losing them signs everyone out and invalidates outstanding links. Anyone who can read them can forge both, so restrict access to the table and its backups.
- **Redis** needs no backup: it only holds cache entries, which rebuild themselves.

## Before going live

- [ ] `ASPNETCORE_ENVIRONMENT=Production`, and every required setting is set (startup fails otherwise).
- [ ] The SPA and `/api` are served from one origin over HTTPS, with the security headers.
- [ ] `ForwardedHeaders__KnownProxies__*` or `ForwardedHeaders__KnownNetworks__*` lists the proxy, and nothing wider.
- [ ] Nothing but the proxy listens on a public interface (`ss -tlnp`); the API's and the dashboard's ports are bound to loopback.
- [ ] Migrations ran before the API started.
- [ ] `/_test_url_cache_` is blocked.
- [ ] Postgres backups run, and a restore has been tested.
