#!/bin/sh
# certbot deploy hook for Cartly's gateway (Aspire's YARP container, Kestrel), which serves the
# certificate from ~/cartly/certs, the folder next to docker-compose.yaml (GATEWAY_BINDMOUNT_0).
# certbot runs it after every successful renewal; run it by hand once after the first issuance.
#
# On the server:
#   sudo certbot certonly --standalone -d cartly.andremelo.me   # port 80 is free: the gateway uses 443 only
#   sudo install -m 0755 cartly-deploy-hook.sh /etc/letsencrypt/renewal-hooks/deploy/cartly.sh
#   sudo RENEWED_LINEAGE=/etc/letsencrypt/live/cartly.andremelo.me /etc/letsencrypt/renewal-hooks/deploy/cartly.sh
#   sudo certbot renew --dry-run
set -eu

lineage="${RENEWED_LINEAGE:-/etc/letsencrypt/live/cartly.andremelo.me}"
deployment=/home/deploy/cartly
# The YARP image's user (`docker image inspect mcr.microsoft.com/dotnet/nightly/yarp:2.3-preview
# --format '{{.Config.User}}'`), which must read the private key.
container_user="${CARTLY_GATEWAY_UID:-1654}"

install -d -m 0755 "$deployment/certs"
install -m 0644 "$lineage/fullchain.pem" "$deployment/certs/fullchain.pem"
install -m 0600 -o "$container_user" "$lineage/privkey.pem" "$deployment/certs/privkey.pem"

# Kestrel reads the certificate at startup.
docker compose --project-directory "$deployment" restart gateway
