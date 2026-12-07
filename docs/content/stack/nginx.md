---
title: "nginx"
weight: 45
---

# nginx

> **Being replaced.** The production edge is now the [YARP gateway]({{< relref "stack/gateway" >}}) ([ADR 033]({{< relref "architecture-decisions/adr-033-yarp-gateway-at-the-edge" >}})). This page and `deploy/nginx/` stay only until the server has moved to it, and for rolling back until then.

## Overview
[nginx](https://nginx.org/) is a web server and reverse proxy. In Cartly's production deployment it runs on the host, outside Docker. It is the only thing listening publicly (ports 80 and 443): it terminates TLS, sends the security headers, and passes each request to one of the Compose containers, which listen on `127.0.0.1` only.

It isn't part of local development. There, the Angular dev server proxies `/api` to the API (`frontend/proxy.conf.mjs`), and Aspire starts everything else.

## Why Cartly uses it
Aspire publishes the app as a Docker Compose file (ADR 002), but it doesn't provide the edge a public site needs:
- **TLS,** with a certificate that renews itself (certbot).
- **One origin** for the app and `/api`. The API has no CORS, and its cookies are SameSite=Strict, so the browser must see both under one host ([ADR 015]({{< relref "architecture-decisions/adr-015-cookie-sessions-aspnetcore-identity" >}})).
- **The SPA fallback:** Aspire's static-site container answers 404 for the app's routes (`/lists/…`), which must get `index.html`.
- **The security headers** the API leaves to its host: the CSP, `nosniff`, `Referrer-Policy`, `X-Frame-Options` and HSTS ([ADR 014]({{< relref "architecture-decisions/adr-014-rate-limiting-and-security-headers" >}})).

A YARP gateway container (Aspire's `PublishWithStaticFiles`) was considered. It would add a container and still need TLS and the SPA fallback somewhere, so the host's nginx does all of it.

## Configuration
- **The site:** `deploy/nginx/cartly.andremelo.me.conf`, installed on the server as `/etc/nginx/sites-available/cartly`, with a symlink in `sites-enabled/`. Its header comment has the install commands.
- **The generic example:** [Deploying]({{< relref "guides/deploying#2-configure-the-reverse-proxy" >}}) has the same file for `cartly.example.com`. A change to one belongs in the other.
- **The ports** must equal `.env`'s `WEB_HOST_PORT` (18081) and `ANGULAR_HOST_PORT` (18082); nginx can't read `.env` ([Deploying, Ports]({{< relref "guides/deploying#ports" >}})).
- **The certificate:** `sudo certbot certonly --nginx -d cartly.andremelo.me`, before enabling the site. Certbot's timer renews it.

## Usage in Cartly

### Routing
`/api/` goes to the API with the prefix removed. The trailing slash on `proxy_pass` replaces the matched `/api/` with `/`:

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
location ^~ /api/ {
    proxy_pass http://127.0.0.1:18081/;
    proxy_hide_header Strict-Transport-Security;   # the API's UseHsts; the header above wins
}
```

Everything else goes to the static site. A path with an extension keeps its real status, so a missing script is a 404 and never `index.html`. Any other path is one of the app's routes: the static site answers 404, and nginx serves `index.html` instead:

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
location ~* \.[a-z0-9]+$ {
    proxy_pass http://127.0.0.1:18082;
    proxy_hide_header Cache-Control;   # the map above decides it
}
location / {
    proxy_pass http://127.0.0.1:18082;
    proxy_hide_header Cache-Control;
    proxy_intercept_errors on;
    error_page 404 = @spa;
}
location @spa {
    rewrite ^ /index.html break;
    proxy_pass http://127.0.0.1:18082;
    proxy_hide_header Cache-Control;
}
```

### TLS
The certificate and its key sit at the top of the file, outside any `server`, which is the http level: nginx keeps one copy of them in memory for every server, as [its HTTPS guide](https://nginx.org/en/docs/http/configuring_https_servers.html) recommends. The protocols and ciphers are in the HTTPS `server` block instead, because Ubuntu's `nginx.conf` already sets `ssl_protocols` at http level (with TLS 1.0 and 1.1):

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
ssl_protocols TLSv1.2 TLSv1.3;
```

`ssl_ciphers` names TLS 1.2's ciphers only, since TLS 1.3's are fixed: Mozilla's "intermediate" list without the DHE ones, all with forward secrecy and AEAD. There's no OCSP stapling, because Let's Encrypt has ended OCSP, and no session cache, which this traffic doesn't need.

HSTS has `includeSubDomains`. Sent by `cartly.andremelo.me`, it covers only `*.cartly.andremelo.me`, never `andremelo.me` or its other subdomains, which only a header from `andremelo.me` itself could reach. There's no `preload`: that needs the parent domain and is hard to undo.

### Compression and caching
Ubuntu's `nginx.conf` turns gzip on, but only for `text/html`. The server block adds the bundles (`text/javascript`, which is what the static site sends for `.js`), CSS, SVG and the API's JSON, from 1 KB up, at level 5. Compressing the API's responses is safe from BREACH: the session cookie is SameSite=Strict, so another site can't make the browser fetch a signed-in response to measure.

`Cache-Control` comes from a `map` at http level and one `add_header` in the server block, never from a location, which would drop the security headers. Angular's hashed bundles change name whenever they change, so browsers keep them a year; everything else of the app, `index.html` and the app's routes included, is `no-cache`, so browsers revalidate it and a deploy shows at once. The API decides its own header (`""` sends none):

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
map $uri $cartly_cache_control {
    default                                                        "no-cache";
    ~^/api/                                                        "";
    "~^/(main|chunk|polyfills|styles)-[A-Za-z0-9_-]{8}\.(js|css)$" "public, max-age=31536000, immutable";
}
```

The static locations hide the static site's own `Cache-Control`, so only the map's is sent.

### Forwarded headers
nginx tells the API who the client is, how they connected, and which prefix it stripped. It overwrites `X-Forwarded-For` with the peer's address, so a client can't pick its own (and with it, its rate-limit partition):

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
proxy_set_header Host $host;
proxy_set_header X-Forwarded-For $remote_addr;   # overwrite: a client can't pick its address
proxy_set_header X-Forwarded-Proto $scheme;
proxy_set_header X-Forwarded-Prefix /api;
```

The API trusts these only from `COMPOSE_SUBNET` (`ForwardedHeaders__KnownNetworks__0`): nginx reaches the containers through Docker's port mapping, so the API sees it coming from that network's gateway. `X-Forwarded-Prefix` becomes the API's `PathBase`, so the API reference links under `/api` ([API Reference]({{< relref "api-reference" >}})).

### Security headers
They're set once, in the `server` block, for the app and the API alike, with HSTS's `includeSubDomains` ([TLS](#tls)). The CSP is the one the Angular dev server sends (`frontend/angular.json`), without its live-reload sources. The API reference is the exception: Scalar's page runs an inline script, so `location ^~ /api/scalar/` has its own CSP with `'unsafe-inline'` for scripts, and repeats every other header.

### Blocked routes
FastEndpoints 8.3 maps `/_test_url_cache_` outside its pipeline, anonymously, listing every route ([ADR 012]({{< relref "architecture-decisions/adr-012-jwt-authentication-fastendpoints" >}})). nginx answers 404 for it:

`deploy/nginx/cartly.andremelo.me.conf`:
```nginx
location ^~ /api/_test_url_cache_ {
    return 404;
}
```

## Project conventions
- **Edit the file in the repository,** then copy it to the server. The server's copy is never edited by hand.
- **Keep the two copies in step:** `deploy/nginx/cartly.andremelo.me.conf` and the example in Deploying.
- **Check before reloading:** `sudo nginx -t && sudo systemctl reload nginx`. A reload keeps the old configuration when the new one is invalid.
- **New public routes** under `/api` need nothing in nginx. A route that must not be public is refused by the API itself, not hidden by nginx; `/_test_url_cache_` is the one exception, until FastEndpoints 8.4.
- **No body size or timeout settings.** Cartly has no uploads, streaming or WebSockets, so nginx's defaults (1 MB bodies, 60-second timeouts) fit. Add `client_max_body_size` or `proxy_read_timeout` to the one location that needs them when one arrives.
- **Codes and tokens go in link fragments** (`/invite#t=…`, `/auth/reset-password#email=…&code=…`). nginx's access log records each request line, query string included, and browsers never send the fragment.

## Gotchas and limitations
Each of these happened while deploying Cartly.
- **`add_header` in a location drops every inherited one.** A location with even one `add_header` gets none of the server block's. That's why the headers live only in the `server` block, and why the Scalar location repeats all of them. `proxy_set_header` inherits the same way.
- **`proxy_pass` with and without a URI differ.** `proxy_pass http://127.0.0.1:18081/;` replaces the matched prefix (`/api/x` becomes `/x`); without the trailing slash, the full path (`/api/x`) is passed on.
- **`^~` beats regex locations.** Without it, `/api/openapi/v1.json` would match the files regex (`\.[a-z0-9]+$`) and go to the static site.
- **Get the certificate before enabling the site.** `nginx -t` fails while the `ssl_certificate` files don't exist, and with it every reload.
- **`sites-available/cartly` must be a file.** Copying the folder (`cp -r`) creates a directory, and nginx fails with `pread() … Is a directory`.
- **Edit the file nginx reads.** A copy in the home directory changes nothing; `sudo nginx -T` prints what's loaded.
- **A 502 usually means the ports don't match.** `error.log` shows `connect() failed (111: Connection refused) while connecting to upstream`: compare the `proxy_pass` ports with `.env`'s and with `ss -tlnp`.
- **DNS must point at this server** before certbot can validate the domain. Check with `dig +short cartly.andremelo.me`.
- **HSTS is sticky.** Browsers remember it for `max-age`, `includeSubDomains` included, so every future `*.cartly.andremelo.me` must serve HTTPS. It never reaches the parent domain.
- **Don't repeat what `nginx.conf` sets at http level.** Ubuntu's sets `gzip on` and `ssl_protocols`. Repeating `gzip on` at the top of the site file fails `nginx -t` as a duplicate, and repeating `ssl_protocols` there adds to its list, so TLS 1.0 and 1.1 stay on. Set them in the `server` block, and check with `sudo nginx -T`.
- **A regex with braces needs quotes.** `{8}` in a `map` or `location` regex ends the block unless the regex is quoted (`unexpected "{"`).
- **A new kind of hashed file needs the cache map.** Fonts or `media/` files Angular starts to emit stay `no-cache` until the map's regex lists them.

## Further reading
- [nginx beginner's guide](https://nginx.org/en/docs/beginners_guide.html)
- [ngx_http_proxy_module](https://nginx.org/en/docs/http/ngx_http_proxy_module.html): `proxy_pass`, `proxy_set_header`, `proxy_intercept_errors`
- [How nginx processes a request](https://nginx.org/en/docs/http/request_processing.html), and the `location` matching order in [ngx_http_core_module](https://nginx.org/en/docs/http/ngx_http_core_module.html#location)
- [Configuring HTTPS servers](https://nginx.org/en/docs/http/configuring_https_servers.html) and Mozilla's [SSL configuration generator](https://ssl-config.mozilla.org/)
- [Certbot's nginx instructions](https://certbot.eff.org/instructions?ws=nginx&os=pip)
- [Configure ASP.NET Core to work with proxy servers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer)
