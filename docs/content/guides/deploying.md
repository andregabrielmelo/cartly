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

The AppHost writes this shape as a Docker Compose deployment. Aspire runs only where you build (your machine or CI): it builds the images, pushes them to a container registry and writes the Compose file. The server runs nothing but Docker Compose, plus certbot for the certificate.

```
       Internet ── 80, 443 ──▶ gateway (TLS, headers, the Angular app's files)
                                  │  /api/* (stripped)
                                  ▼
                            web (the API)
                                  │
                Compose network ($COMPOSE_SUBNET): postgres, cache,
                and migrations, which runs to completion before web starts
     127.0.0.1:$DASHBOARD_HOST_PORT: the Aspire dashboard, through an SSH tunnel
```

**Services:**
- **`gateway`:** `Cartly.Gateway`, the edge ([Gateway]({{< relref "stack/gateway" >}}), [ADR 033]({{< relref "architecture-decisions/adr-033-yarp-gateway-at-the-edge" >}})). It terminates TLS with the host's Let's Encrypt certificate, sends the security headers, serves the `ng build` output (copied into its image when it's built) with `index.html` for the app's routes, and passes `/api` to `web` with YARP.
- **`web`:** the API, from .NET's container publishing. Only the gateway reaches it, on the Compose network.
- **`migrations`:** `Cartly.MigrationService`, which applies the EF Core migrations and exits. `web` waits for it to exit successfully (`depends_on: condition: service_completed_successfully`), so the API never starts on an old schema (section 4).
- **`postgres` and `cache`:** internal to the Compose network, with generated passwords.
- **`compose-dashboard`:** the Aspire dashboard, which receives the services' telemetry.

**Ports:** the gateway publishes 80 and 443 on every interface; the dashboard's port is bound to `127.0.0.1`. Nothing else is published: Docker's published ports bypass the host's firewall.

### Release (where you build)

```bash
docker login ghcr.io                                         # or your registry
Deployment__ImageTag=$(git rev-parse --short HEAD) aspire do push   # builds and pushes web, migrations and gateway
Deployment__ImageTag=$(git rev-parse --short HEAD) aspire publish -o deploy
```

- `aspire do push` asks for `registry-endpoint` (such as `ghcr.io` or `docker.io`) and `registry-repository` (such as `<owner>/cartly`). It tags the three images with `Deployment__ImageTag`, which publishing requires (it stops without one): a tag per commit is what makes a rollback possible.
- `aspire publish -o deploy` writes `deploy/docker-compose.yaml` and `deploy/.env`. Never commit them (the default output folder, `aspire-output/`, is gitignored); `.env` holds the secrets.
- `aspire publish` also asks for `gateway-certs-dir` and `gateway-acme-dir`, the server's folders for the certificate and certbot's challenges (`.env`, below).
- The Angular app is built on `node:24-slim` (the lock file is npm 12's, which the npm 10 in Aspire's default `node:22` image refuses), and its output is copied into the gateway's image: there's no Angular image.

### `.env`

| Variable | Notes |
|---|---|
| `WEB_IMAGE`, `MIGRATIONS_IMAGE`, `GATEWAY_IMAGE` | The pushed images, with their tag. |
| `GATEWAY_CERTS_DIR` | The server's folder holding the certificate for the gateway, such as `/home/deploy/cartly/certs`: `fullchain.pem` and `privkey.pem`, copied from certbot's by `deploy/server/cartly-cert-hook.sh` ([step 9](#9-the-certificate)). Mounted read-only. |
| `GATEWAY_ACME_DIR` | certbot's webroot, such as `/home/deploy/cartly/acme`: the gateway answers Let's Encrypt's challenges from its `.well-known/acme-challenge`. Mounted read-only. |
| `DASHBOARD_HOST_PORT` | The dashboard's loopback port, such as `18080` or `18888`. |
| `COMPOSE_SUBNET` | The Compose network's subnet, such as `172.30.0.0/24`. Pick one that overlaps none of the server's networks (`ip route`, `docker network inspect $(docker network ls -q)`). The API trusts `X-Forwarded-For` only from it (`ForwardedHeaders__KnownNetworks__0`), where the gateway connects from. |
| `WEBAPP_URL` | The app's public address, such as `https://cartly.example.com`, used for the links in emails. |
| `MAILSERVER_HOSTNAME`, `MAILSERVER_PORT`, `MAILSERVER_FROM_ADDRESS`, `MAILSERVER_SECURITY`, `MAILSERVER_USERNAME`, `MAILSERVER_PASSWORD` | The SMTP provider (section 3). With a login, `MAILSERVER_SECURITY` must be `SslOnConnect` or `StartTls`. |
| `JWT_SIGNING_KEY` | `openssl rand -base64 32`. |
| `POSTGRES_PASSWORD`, `CACHE_PASSWORD` | Generated. Keep them: the volumes are initialized with them. |

### Ports

The dashboard's port is the only one the deployment chooses. No standard assigns ports bound only to loopback; pick one above 1023, outside Linux's ephemeral range (32768–60999, `cat /proc/sys/net/ipv4/ip_local_port_range`), and unused on the server (`ss -tlnp`).

The project's own server uses:

| Port | Service | Reached |
|---|---|---|
| `127.0.0.1:18080` | `DASHBOARD_HOST_PORT`, the Aspire dashboard | through an SSH tunnel only ([step 3](#3-harden-ssh)) |
| `80`, `443` | the gateway (8080 and 8443 in its container, whose non-root user can't bind below 1024) | the internet |

Setting `DASHBOARD_HOST_PORT=18888`, the dashboard's own port, lets the login link it prints work through `ssh -L 18888:127.0.0.1:18888` as is.

Aspire also sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on .NET services, which adds a forwarded-headers middleware that trusts every peer. The AppHost removes it from `web`, which keeps its own, trusting only `COMPOSE_SUBNET`, and from `gateway`, which must never take a client's `X-Forwarded-For`: it would become the client's address, and its rate-limit partition.

### The server

Setting one up from scratch, or moving to another: see [A new server, step by step](#a-new-server-step-by-step). Day to day:

- **Start or update:** `docker compose pull && docker compose up -d`. Compose starts `postgres`, runs `migrations` to completion, then starts `web`. If a migration fails, `web` isn't started: read `docker compose logs migrations`.
- **Roll back:** put the previous tag back in `WEB_IMAGE`, `MIGRATIONS_IMAGE` and `GATEWAY_IMAGE`, and `docker compose up -d` again, as long as the schema still suits the older version (section 4: add before you remove). The gateway's routes, headers and TLS settings roll back with it.
- **The dashboard:** `ssh -L 18888:127.0.0.1:<DASHBOARD_HOST_PORT> <server>`, then open `http://localhost:18888`. Its login token is in `docker compose logs compose-dashboard`.
- **Check** that nothing listens publicly but the gateway: `ss -tlnp` shows 80 and 443 (`docker-proxy`) and the dashboard's port on `127.0.0.1` only.
- Back up the volumes (section 7).

### A new server, step by step

For an Ubuntu server, the domain `cartly.example.com`, a `deploy` user and the ports in the table above. The project's own server is `cartly.andremelo.me`. Run the steps in order: DNS must point at the server before certbot runs, and the certificate must exist before the gateway starts.

#### 0. Moving from an old server
Skip this for a fresh start. On the old server, dump the database, then copy the dump to your machine:

```bash
cd ~/cartly && docker compose exec -T postgres pg_dump -U postgres -Fc cartly > cartly.dump
scp deploy@<old-server-ip>:~/cartly/cartly.dump .
```

The dump includes the `data_protection_keys` table, so sessions and emailed links keep working after the move. Redis needs no copy: it only holds cache entries. A day before, lower the DNS record's TTL to 300 seconds, so the switch is quick.

#### 1. The hosting provider's firewall
Allow inbound TCP 22 (only from your own address, if you can), 80 and 443, for IPv4 and IPv6, and nothing else. It's a second layer in front of ufw (step 4).

#### 2. First login as root
Update the system, turn on security updates, and create the user:

```bash
apt update && apt full-upgrade -y && apt install -y unattended-upgrades
adduser deploy && usermod -aG sudo deploy
```

From your own machine, copy your SSH key to it:

```bash
ssh-copy-id deploy@<server-ip>
```

Check that `ssh deploy@<server-ip>` works with the key, in a new terminal. Keep the root session open until step 3 is done.

#### 3. Harden SSH
Keys only, no root, and only `deploy`. The file is named `10-…` because sshd keeps the first value it reads for each setting, and Ubuntu's `50-cloud-init.conf` turns passwords back on:

```bash
sudo tee /etc/ssh/sshd_config.d/10-hardening.conf <<'CONF'
PermitRootLogin no
PasswordAuthentication no
KbdInteractiveAuthentication no
PubkeyAuthentication yes
AllowUsers deploy
MaxAuthTries 3
X11Forwarding no
AllowTcpForwarding no
CONF
```

The dashboard is reached through an SSH tunnel, so `deploy` may forward to its port and nowhere else; without this, the tunnel fails with `administratively prohibited`. A `Match` block applies to every line after it, so it goes at the end of the main file, not in the drop-in:

```bash
sudo tee -a /etc/ssh/sshd_config <<'CONF'

Match User deploy
    AllowTcpForwarding local
    PermitOpen 127.0.0.1:18080
CONF
```

Check the syntax, restart, and log in again from a new terminal before closing the old one. Then read the settings sshd actually applies:

```bash
sudo sshd -t && sudo systemctl restart ssh
sudo sshd -T -C user=deploy,host=x,addr=1.2.3.4 | grep -Ei 'passwordauth|permitroot|tcpforwarding|permitopen'
```

#### 4. The server's firewall
```bash
sudo ufw default deny incoming && sudo ufw default allow outgoing
sudo ufw allow OpenSSH && sudo ufw allow 80/tcp && sudo ufw allow 443/tcp && sudo ufw enable
```

Docker's published ports bypass ufw, which is why the Compose file publishes only the gateway's 80 and 443 (open anyway) and binds the dashboard's port to `127.0.0.1`. `fail2ban` (`sudo apt install -y fail2ban`) adds bans for repeated SSH failures.

#### 5. Shell and tools
```bash
sudo apt install -y btop ncdu jq curl dnsutils tmux git unzip
```

`btop` shows CPU, memory and processes, `ncdu` what fills the disk, `dig` (dnsutils) DNS answers, and `tmux` keeps a session alive if SSH drops.

**GPG over SSH:** anything that asks GPG for a passphrase in an SSH session (`docker login` storing its credentials through `pass`, signing, decrypting) fails with `gpg: signing failed: Inappropriate ioctl for device`, or waits for a prompt that never shows, because GPG can't tell which terminal to ask on. Tell it, in every new shell:

```bash
echo 'export GPG_TTY=$(tty)' >> ~/.bashrc && source ~/.bashrc
```

In fish, add `set -gx GPG_TTY (tty)` to `~/.config/fish/config.fish`.

#### 6. Docker Engine
From Docker's own apt repository, not Ubuntu's `docker.io`:

```bash
sudo install -m 0755 -d /etc/apt/keyrings
sudo curl -fsSL https://download.docker.com/linux/ubuntu/gpg -o /etc/apt/keyrings/docker.asc
echo "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.asc] https://download.docker.com/linux/ubuntu $(. /etc/os-release && echo $VERSION_CODENAME) stable" | sudo tee /etc/apt/sources.list.d/docker.list
sudo apt update && sudo apt install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin
sudo usermod -aG docker deploy
```

Log out and back in for the group to apply. Membership of `docker` is as good as root, so keep `deploy` its only member. If the images are private, log in with a read-only token (`docker login ghcr.io`); if it asks for a GPG passphrase and fails, `GPG_TTY` (step 5) is missing.

#### 7. DNS
Point the `A` record (and `AAAA`, with IPv6) at the server. Wait until `dig +short cartly.example.com` answers the new address: certbot (step 9) fails until it does.

#### 8. Copy the Compose files
From the folder where you ran `aspire publish -o deploy`:

```bash
ssh deploy@<server-ip> 'mkdir -p ~/cartly'
scp deploy/docker-compose.yaml deploy/.env deploy@<server-ip>:~/cartly/
scp deploy/server/cartly-cert-hook.sh deploy@<server-ip>:~/
```

On the server, `chmod 600 ~/cartly/.env`, then check it:
- `DASHBOARD_HOST_PORT` matches the `PermitOpen` line (step 3).
- `GATEWAY_CERTS_DIR` is `/home/deploy/cartly/certs` and `GATEWAY_ACME_DIR` is `/home/deploy/cartly/acme` (or wherever you keep the Compose files).
- `COMPOSE_SUBNET` overlaps none of the server's networks (`ip route`).
- `WEBAPP_URL` is the public address, `https://cartly.example.com`.
- `MAILSERVER_*` is the SMTP provider; with a login, `MAILSERVER_SECURITY` is `SslOnConnect` on port 465 or `StartTls` on 587.
- `WEB_IMAGE`, `MIGRATIONS_IMAGE` and `GATEWAY_IMAGE` carry the tag you mean to run.

#### 9. The certificate
The gateway reads its certificate when it starts, so get one first. Nothing listens on port 80 yet, so certbot can answer the challenge itself (`--standalone`):

```bash
sudo apt install -y certbot
sudo certbot certonly --standalone -d cartly.example.com
```

Install the hook that hands the certificate to the gateway, and run it once: it copies `fullchain.pem` and `privkey.pem` into `~/cartly/certs` for the gateway's container user (uid 1654; Let's Encrypt's key is root's only) and creates certbot's webroot, `~/cartly/acme`:

```bash
sudo install -m 755 ~/cartly-cert-hook.sh /usr/local/bin/cartly-cert-hook
sudo RENEWED_LINEAGE=/etc/letsencrypt/live/cartly.example.com CARTLY_DIR=/home/deploy/cartly cartly-cert-hook
```

Renewals are set up in step 10, once the gateway answers the challenges.

#### 10. Start it
With a dump from step 0, start Postgres alone and restore it before the migrations and the API run:

```bash
cd ~/cartly && docker compose pull && docker compose up -d postgres
docker compose exec -T postgres pg_restore -U postgres -d cartly --clean --if-exists < ~/cartly.dump
```

Then start everything; `migrations` applies whatever is newer than the dump:

```bash
docker compose up -d && docker compose ps
```

`migrations` should have exited with 0, and `web` and `gateway` be running. If not, read `docker compose logs migrations web gateway`.

Now let certbot renew through the gateway: from here on it writes the challenge into the webroot, the gateway serves it on port 80, and the hook installs the new certificate and restarts the gateway (a few seconds, every two to three months). `reconfigure` runs a test renewal first:

```bash
sudo certbot reconfigure --cert-name cartly.example.com --webroot -w /home/deploy/cartly/acme \
  --deploy-hook "CARTLY_DIR=/home/deploy/cartly /usr/local/bin/cartly-cert-hook"
sudo certbot renew --dry-run
```

#### 11. Verify
- `sudo ss -tlnp`: `docker-proxy` on 80 and 443, and the dashboard's port on `127.0.0.1` only.
- `curl -sI https://cartly.example.com/` answers 200 with the CSP, `Strict-Transport-Security: max-age=31536000; includeSubDomains`, `Cache-Control: no-cache` and no `Server` header; `/lists/x` answers 200 (index.html); `/missing.js` and `/api/_test_url_cache_` answer 404.
- `curl -sI -H 'Accept-Encoding: gzip' https://cartly.example.com/main-<hash>.js` (the name is in `index.html`) shows `Content-Encoding: gzip` and `Cache-Control: public, max-age=31536000, immutable`.
- `curl -sI http://cartly.example.com/lists` answers 308 to `https://`.
- `openssl s_client -connect cartly.example.com:443 -tls1_1 </dev/null` fails the handshake, and `-tls1_2` and `-tls1_3` connect.
- `curl -i https://cartly.example.com/api/auth/antiforgery-token` answers 204 with `Set-Cookie`.
- In a browser: `/api/scalar/v1` loads with no CSP errors in the console, and registering sends an email with a button.
- The client's address reaches the API: sign in, then find your own address (not `$COMPOSE_SUBNET`'s gateway) in `docker compose logs web`'s request traces or the dashboard. Over IPv6, Docker's port mapping can hide it behind its proxy ([Gateway, Gotchas]({{< relref "stack/gateway#gotchas-and-limitations" >}})).
- The dashboard: `ssh -L 18080:127.0.0.1:18080 deploy@<server-ip>`, then `http://localhost:18080`, with the token from `docker compose logs compose-dashboard`.
- A 502 from the gateway means it can't reach `web`: `docker compose ps` and `docker compose logs gateway web`.

#### 12. Afterwards
- Schedule the database backups (section 7), off the server.
- Raise the DNS TTL again.
- Retire the old server once the new one has served for a few days.
- Update anything that still points at the old address, such as CI secrets or SSH configs.

## 1. Build the artifacts

- **The API:** `dotnet publish backend/src/Cartly.Web -c Release -o out/api`, or a container image (`dotnet publish ... /t:PublishContainer`). It listens on HTTP behind the proxy (`ASPNETCORE_URLS=http://+:8080`); the proxy speaks HTTPS to the browser.
- **The SPA:** `npm ci && npm run build` in `frontend/`. Serve `frontend/dist/frontend/browser/` as static files, falling back to `index.html` for client-side routes.
- Build both from the same commit: the Angular types are generated from the API's committed OpenAPI document (`npm run api:generate`).

## 2. Configure the reverse proxy

- **Routes:** `/api/*` goes to the API with the `/api` prefix removed; everything else goes to the static files, with `index.html` for the app's routes.
- **TLS** ends at the proxy: TLS 1.2 and 1.3 only. Redirect HTTP to HTTPS there, and send `Strict-Transport-Security` with `includeSubDomains`.
- **Compression and caching:** compress the bundles and the API's JSON, let browsers keep Angular's hashed bundles (`main-…js`, `chunk-…js`, `styles-…css`) for a year, and make everything else of the app revalidate (`no-cache`), so a deploy shows at once.
- **Forwarded headers:** the proxy sets `X-Forwarded-For` (overwriting whatever the client sent), `X-Forwarded-Proto` and `X-Forwarded-Prefix: /api` (the prefix it strips, which becomes the API's `PathBase`, so the API reference's links stay under `/api`). The API honors them only from the addresses in `ForwardedHeaders__KnownProxies__0`, `__1`, ... or the networks in `ForwardedHeaders__KnownNetworks__0`, ... (CIDRs, as narrow as possible). Without that, every client shares one rate-limit partition, and the API thinks requests arrived over HTTP.
- **Security headers** for both the SPA and `/api`: the CSP from `angular.json` (`frontend/angular.json`, the dev server's `headers`, without the `ws:`/`wss:` the dev server's live reload needs), `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `X-Frame-Options`/`frame-ancestors`. The API sends none of its own except HSTS (`UseHsts`, outside Development), so let the proxy's win.
- **The API reference** is public: the OpenAPI document at `/api/openapi/v1.json` and Scalar's page at `/api/scalar/v1`. Scalar's page runs an inline script, so `/api/scalar/` gets its own CSP with `'unsafe-inline'` for scripts; the app's CSP stays strict.
- **Block `/_test_url_cache_`** at the proxy (FastEndpoints 8.3 maps it anonymously; [ADR 012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}})).

For the Compose deployment above, the gateway does all of this: `Cartly.Gateway`, with YARP for `/api` ([Gateway]({{< relref "stack/gateway" >}}) explains each part). Its tests (`backend/tests/Cartly.GatewayTests`) pin the routes, headers, caching and redirects, and its settings ship and roll back with its image. On another platform, give your proxy or ingress the same rules, and check them with the commands in [step 11](#11-verify).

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
- [ ] SSH takes keys only, with no root login and no password ([step 3](#3-harden-ssh)).
- [ ] The hosting provider's firewall allows only 22, 80 and 443.
- [ ] Nothing but the proxy (the gateway) listens on a public interface (`ss -tlnp`); the dashboard's port is bound to loopback.
- [ ] Migrations ran before the API started.
- [ ] `/_test_url_cache_` is blocked.
- [ ] Postgres backups run, and a restore has been tested.
