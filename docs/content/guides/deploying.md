---
title: "Deploying to production"
weight: 40
---

# Deploying to production

Cartly runs in production as the Docker Compose file the AppHost publishes, with a YARP gateway at its edge, on one server ([ADR 033]({{< relref "architecture-decisions/adr-033-compose-deployment" >}})). The AppHost itself never runs on the server: it runs where you build, and the server runs only Docker Compose, with an nginx it shares with other sites in front ([ADR 043]({{< relref "architecture-decisions/adr-043-shared-nginx-edge" >}})). This page is the one home for production: the Compose deployment step by step, then what any production host needs, for another platform (a VM with a reverse proxy, containers behind an ingress, a PaaS).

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

The SPA and the API share **one origin**. The session cookie is `SameSite=Strict` and the API has no CORS, so the browser must see `/api` on the same scheme, host and port as the app. The proxy strips `/api` before forwarding, exactly as the Angular dev server's proxy does (`frontend/proxy.conf.mjs`). [The rules below](#rules-for-any-production-host) describe the same-site alternative (`app.` and `api.` subdomains) and why fully cross-site isn't supported.

## With Docker Compose, from the AppHost

The AppHost writes this shape as a Docker Compose deployment. Aspire runs only where you build (your machine or CI): it builds the images, pushes them to a container registry and writes the Compose file. The server runs nothing but Docker Compose, behind the nginx it shares with other sites, which terminates TLS.

```
            Internet ── 80/443 ──▶ nginx (shared, on the host: TLS, picks the site by host name)
                                     │  HTTP, 127.0.0.1:8080
                                     ▼
                         gateway (YARP: headers, routes)
                                  │                         │
                     /  (everything else)            /api/*  (strip /api)
                                  ▼                         ▼
                      angular (static site)          web (the API)
                                                            │
                     Compose network: postgres, cache, messaging, and migrations,
                     which runs to completion before web starts
     compose-dashboard: the Aspire dashboard, on a host port Docker picks
```

**Services:**

- **nginx** (not in this Compose file): the server's edge for every site on it, installed on the server itself. It owns ports 80 and 443, terminates TLS with a Let's Encrypt certificate per host name, which certbot renews, redirects HTTP to HTTPS, and proxies `cartly.andremelo.me` to `127.0.0.1:8080`. Its files and setup are in [`deploy/nginx/`](https://github.com/andregabrielmelo/cartly/tree/main/deploy/nginx).
- **`gateway`:** Aspire's YARP container, the only service with a fixed host port: plain HTTP on `127.0.0.1:8080`, for nginx. It routes `/api` (stripped) to `web` and everything else to `angular`, serves `index.html` for the app's routes (paths without a file extension), and sets the security headers on every response. [The gateway]({{< relref "stack/gateway" >}}) explains each part.
- **`web`:** the API, from .NET's container publishing. It listens on HTTP at `WEB_PORT`, inside the Compose network only.
- **`migrations`:** an EF Core migration bundle in a small runtime image (Aspire's `AddEFMigrations()`), which applies the migrations and exits. `web` waits for it to exit successfully (`depends_on: condition: service_completed_successfully`), so the API never starts on an old schema (section 4).
- **`angular`:** the `ng build` output in Aspire's static-site container (YARP, port 5000). It serves files and `index.html` at `/`, but answers 404 for Angular's routes (`/lists/…`), which is why the gateway rewrites those to `/index.html`.
- **`postgres`, `cache` and `messaging`** (Postgres, Redis and RabbitMQ): internal to the Compose network, with generated passwords.
- **`compose-dashboard`:** the Aspire dashboard, which receives the services' telemetry.

**Ports:** nginx listens on 80 and 443 on the host itself; the gateway publishes `127.0.0.1:8080`, on loopback only. Every other service is reached by its service name inside the Compose network, except the dashboard: Aspire publishes its port 18888 on a host port Docker picks, on every interface. Docker's published ports bypass ufw, so only the hosting provider's firewall ([step 1](#1-the-hosting-providers-firewall)) keeps it off the internet.

### Release (where you build)

Merging a release or hotfix into `main` does this in CI: [`publish.yml`](https://github.com/andregabrielmelo/cartly/blob/main/.github/workflows/publish.yml) pushes the three images to `ghcr.io/<owner>/cartly/<name>:<commit SHA>`, attaches the Compose file and a blank `env.template` to the run (`deployment-<sha>`), and lists the image references in the run's summary. Its `Deploy` job then puts the release on the server, once [automatic deploys](#automatic-deploys) are set up; until then, run `/opt/cartly/deploy.sh <commit SHA>` on the server. By hand, from the repository's `backend/` (the Aspire CLI comes from the tool manifest, `dotnet tool restore`):

```bash
docker login ghcr.io                                         # or your registry
Deployment__ImageTag=$(git rev-parse HEAD) dotnet aspire do push   # builds and pushes web, migrations and angular
Deployment__ImageTag=$(git rev-parse HEAD) dotnet aspire publish -o deploy
```

- `aspire do push` asks for `registry-endpoint` (such as `ghcr.io` or `docker.io`) and `registry-repository` (such as `<owner>/cartly`), or reads them as `Parameters__registry-endpoint` and `Parameters__registry-repository`. It tags the three images with `Deployment__ImageTag`, which publishing requires (it stops without one): a tag per commit is what makes a rollback possible.
- `aspire publish -o deploy` writes `deploy/docker-compose.yaml` and `deploy/.env`. Never commit them (the default output folder, `aspire-output/`, is gitignored); `.env` holds the secrets.
- The Angular image is built on `node:24-slim`: the lock file is npm 12's, which the npm 10 in Aspire's default `node:22` image refuses.

### `.env`

| Variable                                                                                                                                 | Notes                                                                                                                                                                |
| ---------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `WEB_IMAGE`, `MIGRATIONS_IMAGE`, `ANGULAR_IMAGE`                                                                                         | The pushed images, with their tag.                                                                                                                                   |
| `WEB_PORT`                                                                                                                               | The API's port inside its container, `8080` (the .NET image's default). The gateway's route to `web` uses it too.                                                    |
| `COMPOSE_SUBNET`                                                                                                                         | A free private subnet, such as `172.30.0.0/24`: the Compose network's, and the one the API trusts as its proxy's. Changing it needs `docker compose down` once.      |
| `WEBAPP_URL`                                                                                                                             | The app's public address, such as `https://cartly.example.com`, used for the links in emails.                                                                        |
| `MAILSERVER_HOSTNAME`, `MAILSERVER_PORT`, `MAILSERVER_FROM_ADDRESS`, `MAILSERVER_SECURITY`, `MAILSERVER_USERNAME`, `MAILSERVER_PASSWORD` | The SMTP provider (section 3). With a login, `MAILSERVER_SECURITY` must be `SslOnConnect` or `StartTls`.                                                             |
| `JWT_SIGNING_KEY`                                                                                                                        | Generated by `aspire do prepare-compose` when empty, or `openssl rand -base64 32`. Keep the server's: a new one invalidates every bearer token.                      |
| `TOKEN_HASHING_KEY`                                                                                                                      | Generated by `aspire do prepare-compose` when empty, or `openssl rand -base64 32`. Keep the server's: a new one ends every open invitation.                          |
| `POSTGRES_PASSWORD`, `CACHE_PASSWORD`, `MESSAGING_PASSWORD`                                                                              | Generated. Keep them: the volumes are initialized with them. They go inside connection strings, so use only letters and digits.                                      |

### Forwarded headers

nginx sets `X-Forwarded-For` to the client's address (overwriting whatever the client sent) and `X-Forwarded-Proto: https`. It reaches the gateway through Docker's port mapping, from the Compose network's gateway address, and the gateway appends that address and its own scheme, and sets `X-Forwarded-Prefix: /api`, on every request to the API. The API honors them only from the network in `ForwardedHeaders__KnownNetworks__0`, which the Compose file sets to `COMPOSE_SUBNET`, the subnet it also gives its network, and walks back through every hop in it to the client. Without it, the API sees every request as plain HTTP from the gateway's address: antiforgery refuses to issue tokens and every client shares one rate limit ([The gateway]({{< relref "stack/gateway#forwarded-headers" >}})).

### The server

Setting one up from scratch, or moving to another: see [A new server, step by step](#a-new-server-step-by-step). Day to day:

- **Start or update:** `docker compose pull && docker compose up -d`. Compose starts `postgres`, runs `migrations` to completion, then starts `web`. If a migration fails, `web` isn't started: read `docker compose logs migrations`.
- **Deploy a release:** `/opt/cartly/deploy.sh <commit SHA>` sets the three `*_IMAGE` lines in `.env` to that commit's images, pulls and starts them. `.env` changes only once the release is up; if it fails, the script starts the previous release again. The `Deploy` job runs the same script ([Automatic deploys](#automatic-deploys)).
- **Roll back:** `/opt/cartly/deploy.sh <an older commit SHA>`, as long as the schema still suits the older version (section 4: add before you remove). Each release's SHA is in its Publish run.
- **The dashboard:** `docker compose port compose-dashboard 18888` prints its host port; then `ssh -L 18888:127.0.0.1:<that port> <server>`, and open `http://localhost:18888`. Its login token is in `docker compose logs compose-dashboard`. The port changes when the container is recreated.
- **The certificate** is certbot's: its timer renews it and reloads nginx. `sudo certbot certificates` shows when it expires, and `sudo certbot renew --dry-run` tests the renewal.
- **Check** what listens: `sudo ss -tlnp` shows nginx on 80 and 443, `docker-proxy` on `127.0.0.1:8080` and on the dashboard's port, and nothing else of the deployment's.
- Back up the volumes (section 7).

### Automatic deploys

After `Publish` pushes a release, its `Deploy` job connects to the server over SSH and runs [`deploy/server/deploy.sh`](https://github.com/andregabrielmelo/cartly/blob/main/deploy/server/deploy.sh) with the commit's SHA, sending the release's `docker-compose.yaml` on standard input. The job's key is good for nothing else: `authorized_keys` gives it the script as its forced command, with `restrict` (no shell, no forwarding, no terminal), and the script accepts only a commit SHA. The `deploy` user can run Docker, which is as good as root, so a CI key that could open a shell would put the server in the hands of anyone who reads the secret.

The script deploys only a release whose Compose file is the server's: when the AppHost's topology changes (a new service, a new variable), it prints the difference and fails the job. Put the new `docker-compose.yaml` from the run's `deployment-<sha>` artifact on the server, add any new variable from its `env.template` to `.env`, and run `/opt/cartly/deploy.sh <sha>` by hand. A release that changes the schema is migrated as it's deployed, so every migration must suit the release still running (section 4: add before you remove).

To set it up, once the server runs ([step 9](#9-start-the-data-and-the-api)):

1. **The script.** From the repository, copy it to the server and make it executable: `scp deploy/server/deploy.sh deploy@<server-ip>:/opt/cartly/`, then `chmod 755 /opt/cartly/deploy.sh` there. Try it with the release that's running: `/opt/cartly/deploy.sh <its SHA>`.
2. **The Compose file.** The server's `docker-compose.yaml` must be the one CI writes: if you published it yourself, replace it with the one in the latest Publish run's `deployment-<sha>` artifact.
3. **A key for CI.** On your machine, make a key without a passphrase, used for nothing else:

   ```bash
   ssh-keygen -t ed25519 -N '' -C cartly-deploy -f cartly-deploy
   ```

   On the server, add its public half to `~/.ssh/authorized_keys` as one line, with the forced command in front:

   ```text
   restrict,command="/opt/cartly/deploy.sh" ssh-ed25519 AAAA… cartly-deploy
   ```

4. **The host key**, so the job trusts only your server. On the server, over your own SSH session:

   ```bash
   echo "cartly.example.com $(cut -d' ' -f1,2 /etc/ssh/ssh_host_ed25519_key.pub)"
   ```

5. **GitHub.** In the repository's Settings → Environments, create `production` and add two secrets: `DEPLOY_SSH_KEY`, the private key file `cartly-deploy`, and `DEPLOY_KNOWN_HOSTS`, the line from step 4. Add required reviewers there to approve each deploy. Then, under Settings → Secrets and variables → Actions → Variables, add the repository variable `DEPLOY_HOST`, `cartly.example.com`: the job skips while it's unset. Delete `cartly-deploy` from your machine.
6. **SSH from GitHub.** GitHub's hosted runners connect from many changing addresses, so a provider firewall that allows port 22 only from your own address ([step 1](#1-the-hosting-providers-firewall)) blocks the job. Allow 22 from anywhere (keys only, with fail2ban: [step 3](#3-harden-ssh-fail2ban-and-ufw)), or use a self-hosted runner on another machine with a fixed address.

Check it by running the Publish workflow on `main` (Actions → Publish → Run workflow): the `Deploy` job's log ends with `docker compose ps` and `Deployed <sha>`. To stop automatic deploys, delete `DEPLOY_HOST`; to revoke the key, delete its line from `authorized_keys`.

### Moving behind the shared nginx

Until December 2026 the gateway held port 443 itself, with a certificate from certbot in standalone mode (port 80) copied in by a deploy hook. A server set up that way moves once, by hand: the release's Compose file changes, so the Publish run's `Deploy` job fails, printing the difference, and the old gateway keeps serving. Cartly is down from the moment its gateway leaves 443 until nginx takes it, so prepare first and then run steps 3 and 4 back to back:

1. **Prepare the release.** Back up Postgres (section 7). Download the `deployment-<sha>` artifact of the first Publish run with this change, and compare its `env.template` with `/opt/cartly/.env`: add what's new, and delete the `GATEWAY_BINDMOUNT_0` line. Keep a copy of the old `docker-compose.yaml` and `.env`, for going back.
2. **Prepare nginx.** Check that the firewalls allow port 80. Install the packages, remove Ubuntu's default site, and copy both files of [`deploy/nginx/`](https://github.com/andregabrielmelo/cartly/tree/main/deploy/nginx) to `/etc/nginx/sites-available`, as its README says, but don't link them into `sites-enabled` yet: nginx can't take 443 while the gateway holds it. Remove the old deploy hook, `sudo rm /etc/letsencrypt/renewal-hooks/deploy/cartly.sh`.
3. **Deploy the release:** copy its `docker-compose.yaml` over `/opt/cartly/docker-compose.yaml` and run `/opt/cartly/deploy.sh <sha>`. The gateway now listens on `127.0.0.1:8080` only, and 443 is free.
4. **Enable the sites at once:** link `00-default` and `cartly.andremelo.me` into `sites-enabled`, then `sudo nginx -t && sudo systemctl reload nginx`. The certificate certbot already has keeps working.
5. **Check** `curl -I https://cartly.andremelo.me/` (200, with the CSP and HSTS) and `curl -i https://cartly.andremelo.me/api/auth/antiforgery-token` (204 with `Set-Cookie`).
6. **Move the renewals to nginx,** since standalone mode can't use port 80 any more: `sudo certbot certonly --nginx --force-renewal -d cartly.andremelo.me`, then `sudo certbot renew --dry-run`. Remove the old copy of the certificate: `rm -r /opt/cartly/certs`.

Other sites, such as the portfolio, can be added before or after.

### A new server, step by step

For an Ubuntu server, the domain `cartly.example.com` and a `deploy` user, with the deployment in `/opt/cartly`, owned by `deploy` (step 8 creates it). The project's own server is `cartly.andremelo.me`. Run the steps in order: DNS must point at the server before certbot runs, and the certificate must exist before nginx loads Cartly's site.

#### 0. Moving from an old server

Skip this for a fresh start. On the old server, dump the database, then copy the dump to your machine:

```bash
cd /opt/cartly && docker compose exec -T postgres pg_dump -U postgres -Fc cartly > cartly.dump
scp deploy@<old-server-ip>:/opt/cartly/cartly.dump .
```

The dump includes the `data_protection_keys` table, so sessions and emailed links keep working after the move. Redis needs no copy: it only holds cache entries. A day before, lower the DNS record's TTL to 300 seconds, so the switch is quick.

#### 1. The hosting provider's firewall

Allow inbound TCP 22 (only from your own address, if you can, unless you'll set up [automatic deploys](#automatic-deploys)), 80 (certbot's challenge and nginx's redirect to HTTPS) and 443, for IPv4 and IPv6, and nothing else. It's what keeps the dashboard's published port private, since Docker's published ports bypass ufw (step 4).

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

#### 3. Harden SSH, fail2ban and ufw

The SSH settings live in their own repository, [ssh-hardening](https://github.com/andregabrielmelo/ssh-hardening), so every server gets the same ones. Logged in as `deploy`, with the root session still open:

```bash
sudo apt install -y git
git clone https://github.com/andregabrielmelo/ssh-hardening.git ~/ssh-hardening
sudo ~/ssh-hardening/install.sh --user deploy --permit-open '127.0.0.1:*' \
    --fail2ban --ufw --allow 80/tcp --allow 443/tcp
```

That allows keys only, no root, only `deploy`, and modern algorithms only; bans addresses after repeated SSH failures (fail2ban); and turns on ufw, denying everything incoming but SSH, 80 (certbot's challenge and the redirect to HTTPS) and 443. `--permit-open '127.0.0.1:*'` lets `deploy` forward to the server's loopback addresses and nowhere else, for the dashboard's tunnel (without it, the tunnel fails with `administratively prohibited`); Docker picks the dashboard's port, so any port. The script refuses to run if `deploy` has no key, and asks sshd for the settings it actually applies (`sshd -T`): if another file overrides one, such as a `Match` block in `sshd_config` or Ubuntu's `50-cloud-init.conf`, it names the file and puts the old settings back.

Log in again from a new terminal before closing the old one. If you can't, `sudo ~/ssh-hardening/uninstall.sh` from the open session undoes it. Its [README](https://github.com/andregabrielmelo/ssh-hardening#readme) explains every setting, how to check them, and the host key prompt your machine shows on the next login.

#### 4. The server's firewall

Step 3 turned on ufw. nginx runs on the server itself, so ufw's rules for 80 and 443 apply to it. Docker's published ports bypass ufw: the gateway's is on loopback only, but the dashboard's is on every interface, so only the provider's firewall (step 1) drops it. See the bans with `sudo fail2ban-client status sshd`.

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

Point the `A` record (and `AAAA`, with IPv6) at the server. Wait until `dig +short cartly.example.com` answers the new address: certbot (step 10) can't get the certificate until it does.

#### 8. Copy the Compose files

From the folder where you ran `aspire publish -o deploy`:

```bash
ssh -t deploy@<server-ip> 'sudo install -d -o deploy -g deploy -m 0750 /opt/cartly'
scp deploy/docker-compose.yaml deploy/.env deploy@<server-ip>:/opt/cartly/
```

Adjust the paths if you published elsewhere. On the server, `chmod 600 /opt/cartly/.env`, then check it:

- `WEB_PORT` is `8080`.
- `COMPOSE_SUBNET` is a private subnet no other Docker network on the server uses, such as `172.30.0.0/24` (`docker network inspect $(docker network ls -q) --format '{{.Name}} {{range .IPAM.Config}}{{.Subnet}}{{end}}'` lists the taken ones).
- `WEBAPP_URL` is the public address, `https://cartly.example.com`.
- `MAILSERVER_*` is the SMTP provider; with a login, `MAILSERVER_SECURITY` is `SslOnConnect` on port 465 or `StartTls` on 587.
- `WEB_IMAGE`, `MIGRATIONS_IMAGE` and `ANGULAR_IMAGE` carry the tag you mean to run.

#### 9. Start the data and the API

With a dump from step 0, start Postgres alone and restore it before the migrations and the API run:

```bash
cd /opt/cartly && docker compose pull && docker compose up -d postgres
docker compose exec -T postgres pg_restore -U postgres -d cartly --clean --if-exists < ~/cartly.dump
```

Then start everything; `migrations` applies whatever is newer than the dump:

```bash
docker compose up -d && docker compose ps
```

`migrations` should have exited with 0 and `web` and `gateway` be running. If not, read `docker compose logs migrations web gateway`. `curl -sI http://127.0.0.1:8080/` on the server answers 200 from the gateway.

#### 10. The edge: nginx

The server's shared nginx terminates TLS for Cartly and any other site on it. [`deploy/nginx/`](https://github.com/andregabrielmelo/cartly/tree/main/deploy/nginx) has the files, and its README the commands:

1. Copy the folder to the server: `scp -r deploy/nginx deploy@<server-ip>:~/`, from the repository's root.
2. Install nginx (1.25.1 or later, for `http2 on`; `nginx -v` shows it) and certbot, and replace Ubuntu's default site with `00-default.conf`, once per server.
3. Get the certificate, `sudo certbot certonly --nginx -d cartly.example.com`, before enabling Cartly's site: `nginx -t` fails while its files are missing. Certbot's timer renews it and reloads nginx.
4. Install `cartly.andremelo.me.conf` with your host name in `server_name` and the certificate's paths, then `sudo nginx -t && sudo systemctl reload nginx`.

If nginx is already running for other sites, only steps 3 and 4 are Cartly's.

#### 11. Verify

- `sudo ss -tlnp`: nginx on 80 and 443, `docker-proxy` on `127.0.0.1:8080` and on the dashboard's port, and nothing else of the deployment's on a public address.
- `curl -I https://cartly.example.com/` answers 200 with the CSP and HSTS headers; `/lists/x` answers 200 (index.html); `/missing.js` answers 404.
- `curl -i https://cartly.example.com/api/auth/antiforgery-token` answers 204 with `Set-Cookie`, and `/api/nonexistent` the API's 404.
- In a browser: registering sends an email with a button.
- The dashboard: `docker compose port compose-dashboard 18888`, then `ssh -L 18888:127.0.0.1:<port> deploy@<server-ip>` and `http://localhost:18888`, with the token from `docker compose logs compose-dashboard`. From another machine, the dashboard's port must not answer.
- A 502 means a proxy can't reach its upstream: `/var/log/nginx/error.log` names `127.0.0.1:8080` when the gateway is down, and `docker compose logs gateway` names the service the gateway can't reach; `docker compose ps` shows whether it's running.

#### 12. Afterwards

- Set up [automatic deploys](#automatic-deploys), if you want each release deployed as it's published.
- Schedule the database backups (section 7), off the server.
- Raise the DNS TTL again.
- Retire the old server once the new one has served for a few days.
- Update anything that still points at the old address, such as CI secrets or SSH configs.

## With Azure Container Apps, from the AppHost {#with-azure-container-apps}

The same AppHost can deploy to Azure instead ([ADR 050]({{< relref "architecture-decisions/adr-050-azure-container-apps" >}})): the five containers in Azure Container Apps, the database in Azure Database for PostgreSQL. It creates its own, empty database; the server's deployment isn't touched.

You need an Azure subscription, the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli), Docker and an SMTP account. **It costs money while it exists:** Redis, RabbitMQ, the database, the image registry and the logs are billed even with no visitors. Check the [pricing calculator](https://azure.microsoft.com/pricing/calculator/) for your region and set a budget alert first.

From `backend/`, after `dotnet tool restore`:

```bash
az login
export Deployment__Target=azure
export Azure__SubscriptionId=<subscription id> Azure__Location=brazilsouth Azure__ResourceGroup=cartly

dotnet aspire publish -o /tmp/cartly-azure   # writes the Bicep files only: creates nothing, costs nothing
dotnet aspire deploy                         # creates everything and starts the app
```

- `aspire deploy` asks for the `mailserver-*` values, or reads them as `Parameters__mailserver_hostname` and so on. They mean the same as [on the server](#env).
- Aspire saves its answers and the passwords and keys it generated in `~/.aspire/deployments/`, in plain text, and reads them on the next deployment. Deploy from the same machine, keep that folder private and back it up: new keys would sign everyone's bearer tokens out and void open invitations.
- The app's address is `https://gateway.<environment>.<region>.azurecontainerapps.io`. The API uses it for the links in emails, so a custom domain needs `WebApp__Url` changed in `AppHost.cs` too.
- `dotnet aspire destroy` deletes the resource group with everything in it, the database included.

**Check after the first deployment**, since this target hasn't run on a real subscription yet:

1. The app opens at the gateway's address, and signing in as a guest works. If signing in fails, compare the addresses in the API's logs with `ForwardedHeaders__KnownNetworks__0` (`AzureExtensions.ContainerAppsNetwork`): the API must trust the network the gateway connects from.
2. `web`'s log shows the migrations applied.
3. Registering an account delivers the confirmation email.
4. A request to `web` from outside is refused: only `gateway` has a public address.

## Rules for any production host

The Compose deployment above follows these; sections 1 to 7 below apply them step by step on another platform.

- **Serve the SPA and `/api` from one origin** (as Cartly does): the host strips `/api` before forwarding to the API, as the dev server proxy does, so the session and antiforgery cookies (`SameSite=Strict`) stay first-party and no CORS is needed.
    - `app.example.com` with `api.example.com` (same site, different origins) also works: enable CORS on the API for exactly the app's origin with credentials, and send requests `withCredentials`. Angular's HttpClient then no longer adds the antiforgery header by itself (it only does for same-origin URLs), so add it in an interceptor.
    - A fully cross-site SPA and API needs a `SameSite=None; Secure` cookie and is not supported as is.
- **Security headers from the host,** for the SPA and `/api`: `Content-Security-Policy` (strict, as the CSP-compatible build in [Best practices]({{< relref "architecture/best-practices#security-headers" >}}) allows), `X-Content-Type-Options: nosniff`, `Referrer-Policy: strict-origin-when-cross-origin`, `X-Frame-Options: DENY` (or `frame-ancestors 'none'`), and `Strict-Transport-Security` over HTTPS. The API sends none of its own.
- **List the proxies in front of the API** in `ForwardedHeaders__KnownProxies__0` (and `__1`, ...), as IP addresses, or, when the proxy's address isn't fixed (a Docker network's gateway), the narrowest network it connects from in `ForwardedHeaders__KnownNetworks__0`, as a CIDR; in JSON settings they're the arrays `ForwardedHeaders:KnownProxies` and `ForwardedHeaders:KnownNetworks`. Only then are `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Prefix` honored; without it, every client behind the proxy shares the proxy's rate limit partition.
- **The web app's address:** `WebApp__Url` is the public URL of the web app, where the confirmation, reset and invitation links lead. Startup fails without it. It comes from configuration, never from the request's `Host` or `Origin`, which a client sets.
- **Data Protection keys** (which protect the confirmation and reset codes) are in the `data_protection_keys` table, so every instance shares them. Anyone who can read that table can forge codes; add `ProtectKeysWith...` (a certificate or key vault) if the database isn't trusted enough.
- **Sign-out ends one browser's session.** A copied session cookie stays valid until it expires (14 days, sliding) or the account's security stamp changes (a password change or reset); see [ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}}). The Data Protection keys in Postgres also protect the cookie, so every instance accepts it.
- **Rate limits are per instance.** The limiter is in memory; with several instances, each counts separately, so use a distributed limiter or limit at the edge (WAF, CDN), which also stops attacks spread over many addresses.
- **The API reference is public** (`/openapi/v1.json` and Scalar's `/scalar/v1`, anonymous in every environment; Swagger UI only in Development). It documents routes the public web app already calls, and every call made from it still needs a session or a bearer token. The host sends `X-Forwarded-Prefix` with the prefix it strips, so the page's links stay under it, and gives Scalar's page a CSP that allows its inline script ([API Reference]({{< relref "stack/openapi" >}})).
- **Keep codes and tokens out of URLs a server sees.** Access logs, proxies and `Referer` record query strings, so emailed links carry them in the fragment (`#code=…`), which browsers never send.
- **Never set `FastEndpoints__ExposeTestUrlCache`.** It maps `GET /_test_url_cache_`, which lists every route and endpoint type to anyone, for FastEndpoints' test helpers. FastEndpoints 9 maps it only when that setting is `true`, and Cartly never sets it.

## 1. Build the artifacts

- **The API:** `dotnet publish backend/src/Cartly.Web -c Release -o out/api`, or a container image (`dotnet publish ... /t:PublishContainer`). It listens on HTTP behind the proxy (`ASPNETCORE_URLS=http://+:8080`); the proxy speaks HTTPS to the browser.
- **The SPA:** `npm ci && npm run build` in `frontend/`. Serve `frontend/dist/frontend/browser/` as static files, falling back to `index.html` for client-side routes.
- Build both from the same commit: the Angular types are generated from the API's committed OpenAPI document (`npm run api:generate`).

## 2. Configure the reverse proxy

The Compose deployment's gateway and the shared nginx in front of it do all of this ([The gateway]({{< relref "stack/gateway" >}})): nginx TLS, the gateway the rest. Any other proxy, ingress or CDN in front of Cartly needs the same:

- **Routes:** `/api/*` goes to the API with the `/api` prefix removed; everything else goes to the static files, with `index.html` for the app's routes (paths without a file extension), so a missing file stays a 404.
- **TLS** ends at the proxy. Redirect HTTP to HTTPS there, if it listens on HTTP at all, and send `Strict-Transport-Security`.
- **Forwarded headers:** the proxy sets `X-Forwarded-For` (overwriting whatever the client sent), `X-Forwarded-Proto` and `X-Forwarded-Prefix: /api` (the prefix it strips, which becomes the API's `PathBase`, so the API reference's links stay under `/api`). The API honors them only from the addresses in `ForwardedHeaders__KnownProxies__0`, `__1`, ... or the networks in `ForwardedHeaders__KnownNetworks__0`, ... (CIDRs, as narrow as possible). Without that, every client shares one rate-limit partition, and the API thinks requests arrived over HTTP.
- **Security headers** for both the SPA and `/api`, on every response: the CSP from `angular.json` (`frontend/angular.json`, the dev server's `headers`, without the `ws:`/`wss:` the dev server's live reload needs), `X-Content-Type-Options: nosniff`, `Referrer-Policy`, `X-Frame-Options`/`frame-ancestors`. The API sends none of its own except HSTS (`UseHsts`, outside Development), so let the proxy's win.
- **The API reference** is public: the OpenAPI document at `/api/openapi/v1.json` and Scalar's page at `/api/scalar/v1`. Scalar's page runs an inline script, so `/api/scalar/` needs its own CSP with `'unsafe-inline'` for scripts; the app's CSP stays strict. The gateway has that route ([The gateway]({{< relref "stack/gateway" >}}), Security headers).

Check it from outside:

- `https://cartly.example.com/lists/x` returns the app, and `/missing.js` a 404;
- `/api/auth/antiforgery-token` returns 204 with its cookies, and `/api/nonexistent` the API's 404;
- the API's and the dashboard's ports don't answer from another machine.

## 3. Settings and secrets

Everything is an environment variable (`Section__Key`); `appsettings.json` only holds log levels. Required settings are validated at startup, so a missing one stops the API with the setting's name in the error.

| Setting                                                                                                                                       | Required                         | Notes                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                   |
| --------------------------------------------------------------------------------------------------------------------------------------------- | -------------------------------- | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `ASPNETCORE_ENVIRONMENT`                                                                                                                      | yes                              | `Production`. Never `Development`: it seeds demo accounts and maps the health probes and API reference without protection.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| `ConnectionStrings__cartly`                                                                                                                   | yes                              | Postgres. A secret: keep it in your platform's secret store, not in an image or a file in the repository.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                               |
| `ConnectionStrings__cache`                                                                                                                    | yes                              | Redis for HybridCache's L2, shared by every instance. The API doesn't start without it; while Redis is down, reads fall back to each instance's memory and writes that invalidate entries answer 500 ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})).                                                                                                                                                                                                                                                                                                                                         |
| `ConnectionStrings__messaging`                                                                                                                | yes                              | RabbitMQ, for the email queue. The API doesn't start without the setting, but runs while RabbitMQ is down: emails sent meanwhile are lost ([ADR 049]({{< relref "architecture-decisions/adr-049-emails-through-rabbitmq" >}})).                                                                                                                                                                                                                                                                                                                                                                                         |
| `Mailserver__Hostname`, `Mailserver__Port`, `Mailserver__FromAddress`, `Mailserver__Security`, `Mailserver__Username`, `Mailserver__Password` | yes (the login: both or neither) | The SMTP provider. `Security` is MailKit's `SecureSocketOptions` (`Auto` by default). With a user name and password the sender logs in, and only ever over TLS: startup fails unless `Security` is `SslOnConnect` (port 465, TLS from the first byte) or `StartTls` (port 587, STARTTLS required). Without them it connects without a login, as to Mailpit. For Resend: `smtp.resend.com`, port `465`, `Security` `SslOnConnect`, user name `resend`, an API key as the password (a secret), and a `FromAddress` on a domain you've verified in Resend (with its SPF and DKIM records), such as `no-reply@example.com`. |
| `WebApp__Url`                                                                                                                                 | yes                              | The public URL of the app (`https://app.example.com`). Confirmation, reset and list invitation links open it.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| `Authentication__Jwt__SigningKey`                                                                                                             | yes                              | Signs the bearer tokens of `POST /auth/token` ([ADR 018]({{< relref "architecture-decisions/adr-018-bearer-tokens-for-non-browser-clients" >}})). At least 32 random bytes (`openssl rand -base64 32`), the same on every instance. A secret: anyone holding it can sign a token for any user. Rotating it invalidates every token.                                                                                                                                                                                                                                                                                     |
| `TokenHashing__Key`                                                                                                                           | yes                              | The key invitation tokens are hashed with (HMAC-SHA256, [ADR 021]({{< relref "architecture-decisions/adr-021-list-sharing-and-invitations" >}})). At least 32 random bytes (`openssl rand -base64 32`), the same on every instance. A secret: with it and a copy of the database, someone could check invitation tokens. Rotating it makes every open invitation unusable.                                                                                                                                                                                                                                              |
| `Authentication__Jwt__TokenLifetimeMinutes`                                                                                                   | no                               | 15 by default. Tokens can't be revoked before they expire, so keep it short.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| `ForwardedHeaders__KnownProxies__0`, ...                                                                                                      | behind a proxy                   | The proxy's addresses.                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                  |
| `ForwardedHeaders__KnownNetworks__0`, ...                                                                                                     | behind a proxy                   | Networks (CIDRs) the proxy connects from, when its address isn't fixed, such as a Docker network's subnet. The Compose deployment sets it to `COMPOSE_SUBNET` (Forwarded headers, above).                                                                                                                                                                                                                                                                                                                                                                                                                               |
| `RateLimiting__*`                                                                                                                             | no                               | Defaults: 600/min per user, 120/min per address, 5/min on the account endpoints, 20/min per user on invitations (`RateLimiting__InvitationPermitLimit`). They count per instance.                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| `Caching__Expiration`, `Caching__LocalExpiration`, `Caching__Profiles__{Name}__*`                                                             | no                               | Cache lifetimes ([ADR 017]({{< relref "architecture-decisions/adr-017-hybrid-cache" >}})).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                              |
| `OTEL_EXPORTER_OTLP_ENDPOINT`                                                                                                                 | no                               | Sends logs, traces and metrics to an OpenTelemetry collector (`ServiceDefaults`).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                       |
| `Database__ApplyMigrationsOnStartup`                                                                                                          | no                               | Makes the API migrate on startup. Leave it off in production: the `migrations` service does it (next step).                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                             |

## 4. Migrate the database

Migrations are applied by a **separate step that finishes before the new API version starts**, never by the API itself:

- **With Docker Compose and Aspire** (above), that step is the `migrations` service: an EF Core migration bundle, published as an image by Aspire's `AddEFMigrations()` (`PublishAsMigrationBundle`), that applies the pending migrations, creating the database if it's missing, then exits, with a non-zero code on failure. It retries while Postgres is still starting (`ApplicationDatabaseContextFactory`, which also builds the same model as `AddApplicationDatabase`). The AppHost declares `api.WaitForCompletion(migrations)`, which locally holds the API back until `dotnet ef database update` has finished and in the Compose file becomes `web`'s `depends_on: migrations: condition: service_completed_successfully`; the service has `restart: "no"`. It never seeds.
- **Elsewhere,** a migration bundle, built with the release:
    ```bash
    dotnet ef migrations bundle --project backend/src/Cartly.Infrastructure \
      --startup-project backend/src/Cartly.Web -o out/migrate --self-contained
    ```
    Run `out/migrate --connection "<connection string>"` from your pipeline.
- Or an idempotent SQL script for a DBA to review and apply: `dotnet ef migrations script --idempotent ...`.

Write migrations so the previous API version still works against the new schema (add before you remove), because old and new instances overlap during a rolling deployment. Seed data never runs outside Development.

## 5. Health probes

The probes (`/alive`, `/health`) are mapped only in Development. To use them for your platform's liveness and readiness checks, map them in production on purpose: mark them `AllowAnonymous()`, add them to `EndpointAuthorization`'s anonymous routes, and keep them on an internal port or path that the proxy doesn't expose ([Best practices: Health checks]({{< relref "architecture/best-practices#health-checks" >}})). Redis has no health check: it's optional, and the API keeps serving reads without it.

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
- [ ] SSH takes keys only, with no root login and no password ([step 3](#3-harden-ssh-fail2ban-and-ufw)).
- [ ] The hosting provider's firewall allows only 22, 80 and 443.
- [ ] Nothing but the proxy is reachable from the internet; the API has no published port, and the provider's firewall drops the dashboard's.
- [ ] Migrations ran before the API started.
- [ ] With automatic deploys, the CI key's line in `authorized_keys` starts with `restrict,command="/opt/cartly/deploy.sh"`, and its secrets are in the `production` environment.
- [ ] Postgres backups run, and a restore has been tested.
