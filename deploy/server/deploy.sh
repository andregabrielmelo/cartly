#!/usr/bin/env bash
# Deploys one published release of Cartly on the server: points WEB_IMAGE, MIGRATIONS_IMAGE and
# ANGULAR_IMAGE at the commit's images, pulls them and starts them with Docker Compose, which runs
# the migrations before the API. publish.yml's Deploy job runs it over SSH as the forced command of
# its own key, so that key can run nothing else (deploying.md, Automatic deploys). Run it by hand
# to deploy or roll back to any published commit.
#
# On the server:
#   install -m 0755 deploy.sh /opt/cartly/deploy.sh
#   /opt/cartly/deploy.sh <commit SHA>
#
# Over SSH the commit is the command the client asked for (SSH_ORIGINAL_COMMAND). When the release's
# docker-compose.yaml arrives on standard input, as CI sends it, the script refuses a release whose
# Compose file differs from the server's: a topology change needs the new file, and any new .env
# variable, put in place by hand first.
#
# .env changes only once the release is up. If pulling or starting it fails, the script starts the
# release .env still names again, and exits non-zero.
set -euo pipefail

deployment="${CARTLY_DEPLOYMENT:-/opt/cartly}"
images=(WEB_IMAGE MIGRATIONS_IMAGE ANGULAR_IMAGE)

fail() {
    echo "error: $*" >&2
    exit 1
}

tag="${1:-${SSH_ORIGINAL_COMMAND:-}}"
[[ $tag =~ ^[0-9a-f]{40}$ ]] || fail "expected a full commit SHA (40 lowercase hex digits), got '$tag'"

cd "$deployment"

exec 9> .deploy.lock
flock -n 9 || fail "another deploy is running"

if [[ ! -t 0 ]]; then
    incoming="$(mktemp)"
    trap 'rm -f "$incoming"' EXIT
    cat > "$incoming"
    if [[ -s $incoming ]] && ! cmp -s "$incoming" docker-compose.yaml; then
        diff -u docker-compose.yaml "$incoming" >&2 || true
        fail "this release's docker-compose.yaml differs from the server's (diff above). Replace it with the one in the release's deployment-$tag artifact, add any new variable from its env.template to .env, then run: /opt/cartly/deploy.sh $tag"
    fi
fi

# The new references, exported: Compose prefers the shell's variables to .env's.
for name in "${images[@]}"; do
    current="$(grep -E "^$name=" .env | tail -n 1 | cut -d= -f2- || true)"
    [[ ${current##*/} == *:* ]] || fail "$name in .env should look like registry/repository/name:tag, got '$current'"
    export "$name=${current%:*}:$tag"
done

echo "Deploying $tag"
if ! docker compose pull --quiet || ! docker compose up -d; then
    echo "Deploying $tag failed; starting the release .env names again" >&2
    env -u WEB_IMAGE -u MIGRATIONS_IMAGE -u ANGULAR_IMAGE docker compose up -d || true
    exit 1
fi

for name in "${images[@]}"; do
    sed -i "s#^$name=.*#$name=${!name}#" .env
done

docker compose ps
echo "Deployed $tag"
