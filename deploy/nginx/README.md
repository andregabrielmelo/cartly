# The server's shared nginx

An example of one nginx, installed on the server itself, in front of every project the server hosts. It owns ports 80 and 443, terminates TLS, and picks the project by host name. Each project is its own Docker Compose deployment that publishes one port, on `127.0.0.1` only.

```
Internet ── 80, 443 ──▶ nginx ─┬─ cartly.andremelo.me ──▶ 127.0.0.1:8080  Cartly's gateway
                               └─ another host name   ──▶ 127.0.0.1:<its own port>
```

| File | What it is |
|---|---|
| `00-default.conf` | Once per server: HTTP to HTTPS for every site, and no answer for unknown host names |
| `cartly.andremelo.me.conf` | Cartly's site: one file like it per host name |

## Install

On the server, from a copy of this folder. Nothing else may hold ports 80 and 443 (`sudo ss -tlnp`).

The sites use `http2 on`, which needs nginx 1.25.1 or later (`nginx -v`). On an older one, such as Ubuntu 24.04's, install nginx from [nginx.org's packages](https://nginx.org/en/linux_packages.html#Ubuntu), or replace it and the `listen` lines' `ssl` with `ssl http2`.

The decision is in [ADR 043](../../docs/content/architecture-decisions/adr-043-shared-nginx-edge.md), and the rest of the server's setup in [Deploying to production](../../docs/content/guides/deploying.md).

```bash
sudo apt install -y nginx certbot python3-certbot-nginx
```

```bash
sudo rm -f /etc/nginx/sites-enabled/default
```

```bash
sudo cp 00-default.conf /etc/nginx/sites-available/00-default
```

```bash
sudo ln -s /etc/nginx/sites-available/00-default /etc/nginx/sites-enabled/00-default
```

```bash
sudo nginx -t && sudo systemctl reload nginx
```

Then add each site.

## Add a site

The steps below are Cartly's. For another project, copy `cartly.andremelo.me.conf`, and change the host name (`server_name` and the certificate's paths) and the port in `proxy_pass` to one no other project uses. An app that sets no security headers itself needs them in its site file (`add_header … always`).

1. Point the host name's DNS at the server, and check it with `dig +short cartly.andremelo.me`.
2. Get the certificate, before enabling the site. Certbot's timer renews it and reloads nginx:

   ```bash
   sudo certbot certonly --nginx -d cartly.andremelo.me
   ```

3. Install the site and reload nginx, which keeps the old configuration if the new one is invalid:

   ```bash
   sudo cp cartly.andremelo.me.conf /etc/nginx/sites-available/cartly.andremelo.me
   ```

   ```bash
   sudo ln -s /etc/nginx/sites-available/cartly.andremelo.me /etc/nginx/sites-enabled/cartly.andremelo.me
   ```

   ```bash
   sudo nginx -t && sudo systemctl reload nginx
   ```

4. Check it from your machine. The second must answer 204 with `Set-Cookie`:

   ```bash
   curl -I https://cartly.andremelo.me/
   ```

   ```bash
   curl -i https://cartly.andremelo.me/api/auth/antiforgery-token
   ```

A 502 means nothing answers on the site's port: compare `proxy_pass` with `docker compose ps`, and read `/var/log/nginx/error.log`.
