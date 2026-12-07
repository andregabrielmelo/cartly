#!/usr/bin/env bash
# certbot's deploy hook for the gateway (docs/content/guides/deploying.md, step 10). certbot runs it
# as root after each renewal, with RENEWED_LINEAGE=/etc/letsencrypt/live/<domain>. It copies the
# certificate and its key into $CARTLY_DIR/certs for the gateway's container user (uid 1654, the
# .NET image's app user: Let's Encrypt's key is readable by root only), makes sure certbot's webroot
# exists, and restarts the gateway, which reads the certificate only when it starts.
#
# Install: sudo install -m 755 cartly-cert-hook.sh /usr/local/bin/cartly-cert-hook
# Run once by hand before the first deployment:
#   sudo RENEWED_LINEAGE=/etc/letsencrypt/live/<domain> CARTLY_DIR=<dir> cartly-cert-hook
# then give it to certbot:
#   sudo certbot reconfigure --cert-name <domain> --webroot -w <dir>/acme \
#     --deploy-hook "CARTLY_DIR=<dir> /usr/local/bin/cartly-cert-hook"
set -euo pipefail

dir="${CARTLY_DIR:-/home/deploy/cartly}"
lineage="${RENEWED_LINEAGE:?run by certbot, or with RENEWED_LINEAGE=/etc/letsencrypt/live/<domain>}"
app_uid=1654

install -d -o "$app_uid" -g "$app_uid" -m 700 "$dir/certs"
install -o "$app_uid" -g "$app_uid" -m 600 "$lineage/fullchain.pem" "$dir/certs/fullchain.pem"
install -o "$app_uid" -g "$app_uid" -m 600 "$lineage/privkey.pem" "$dir/certs/privkey.pem"

# certbot --webroot writes the challenges here; the gateway serves them, read-only.
install -d -m 755 "$dir/acme/.well-known/acme-challenge"

cd "$dir"
# Before the first deployment there's no gateway to restart.
if docker compose ps --status running --services 2>/dev/null | grep -qx gateway; then
    docker compose restart gateway
fi
echo "Installed the certificate from ${lineage} for the gateway"
