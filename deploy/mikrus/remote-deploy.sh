#!/usr/bin/env bash
# Runs ON the Mikrus VPS (piped over ssh by pipelines/pipeline-deploy-on-mikrus-vps.yml).
# Idempotent: first run creates .env with generated secrets, later runs redeploy the code and keep
# the data. Usage: remote-deploy.sh <code-tarball> <admin-email> <reset-database true|false>
set -euo pipefail

TARBALL="$1"; ADMIN_EMAIL="$2"; RESET="${3:-false}"
APP_DIR=/var/AuditTrailReview
COMPOSE=(docker compose --project-directory . -f docker/docker-compose.postgres.yml)

if ! command -v docker >/dev/null 2>&1; then
  echo "Docker not found, installing"
  curl -fsSL https://get.docker.com | sh
fi
docker compose version >/dev/null

mkdir -p "$APP_DIR"
tar xzf "$TARBALL" -C "$APP_DIR"
rm -f "$TARBALL"
cd "$APP_DIR"

# Letters and digits only: the value goes into an Npgsql connection string and a compose file.
# (The admin password gets a trailing "!" added below: the WebApp policy requires a special character.)
gen_pwd() { openssl rand -base64 48 | tr -d '/+=\n' | cut -c1-24; }

if [ ! -f .env ]; then
  # Postgres only reads POSTGRES_PASSWORD when it first initializes its volume. A volume left by an
  # earlier deployment keeps its old password (and its data is encrypted with the old key), so new
  # secrets would never match it: the apps would fail with "password authentication failed".
  if [ "$RESET" != "true" ] && docker volume inspect gxpaudittrail_postgres_data >/dev/null 2>&1; then
    echo "An existing database volume (gxpaudittrail_postgres_data) was found but there is no .env with its secrets." >&2
    echo "Run the pipeline again with resetDatabase ticked (DELETES the old data), or restore the old .env." >&2
    exit 1
  fi
  echo "Creating .env with generated secrets"
  umask 077
  {
    echo "ENCRYPTION_KEY=$(openssl rand -base64 32)"
    echo "POSTGRES_PASSWORD=$(gen_pwd)"
    echo "SEED_ADMIN_EMAIL=$ADMIN_EMAIL"
    echo "SEED_ADMIN_PASSWORD=$(gen_pwd)aA1!"
    echo "POSTGRES_BIND=127.0.0.1"
    echo "TRUSTED_PROXY_NETWORK=172.16.0.0/12"
  } > .env
  chmod 600 .env
else
  echo ".env already present, keeping it (Postgres password and encryption key are fixed at first start)"
fi

if [ "$RESET" = "true" ]; then
  echo "resetDatabase=true: removing containers and the database volume"
  "${COMPOSE[@]}" down -v || true
fi

# The images are built here on the VPS, and every deploy leaves the previous images (now untagged)
# and the BuildKit cache behind. A Mikrus disk is small, so a few redeploys filled it and the build
# failed with "no space left on device". Drop both before building. This never touches volumes, so
# the database (gxpaudittrail_postgres_data) and backups are safe; running containers keep their
# images because prune only removes images no container uses.
echo "Freeing disk space: removing Docker build cache and unused images"
docker builder prune -af >/dev/null || true
docker image prune -af >/dev/null || true

# Four images build in parallel from the .NET SDK image; below ~4 GB free that does not fit.
MIN_FREE_KB=$((4 * 1024 * 1024))
# With the containerd image store the layers live under /var/lib/containerd (that is where the
# failed build wrote), not under DockerRootDir, so check both and use the smaller value.
DOCKER_ROOT="$(docker info --format '{{.DockerRootDir}}' 2>/dev/null || echo /var/lib/docker)"
FREE_KB="$(df -Pk "$DOCKER_ROOT" | awk 'NR==2 {print $4}')"
if [ -d /var/lib/containerd ]; then
  CTR_FREE_KB="$(df -Pk /var/lib/containerd | awk 'NR==2 {print $4}')"
  [ "$CTR_FREE_KB" -lt "$FREE_KB" ] && FREE_KB="$CTR_FREE_KB"
fi
echo "Free disk space for Docker: $((FREE_KB / 1024)) MB"
if [ "$FREE_KB" -lt "$MIN_FREE_KB" ]; then
  echo "Not enough free disk space to build the images: $((FREE_KB / 1024)) MB free, at least $((MIN_FREE_KB / 1024)) MB needed." >&2
  echo "Check what uses it with: df -h; docker system df; du -xh / --max-depth=2 | sort -h | tail -20" >&2
  exit 1
fi

"${COMPOSE[@]}" build
"${COMPOSE[@]}" up -d
# The images the old containers ran on are unused now that up -d replaced them; drop them right
# away instead of leaving them for the next deploy.
docker image prune -f >/dev/null || true

code() { curl -s -o /dev/null -w '%{http_code}' --max-time 10 "$1" || true; }
wait_for() {  # name url accepted-codes-regex
  for i in $(seq 1 36); do
    c="$(code "$2")"
    if [[ "$c" =~ $3 ]]; then echo "$1 is up (HTTP $c)"; return 0; fi
    echo "Waiting for $1 ($i/36, last HTTP $c)"; sleep 5
  done
  echo "$1 did not come up" >&2
  "${COMPOSE[@]}" ps >&2 || true
  "${COMPOSE[@]}" logs --tail 80 >&2 || true
  return 1
}
wait_for WebApp http://localhost:8080/ '^(200|30[0-9])$'
wait_for API http://localhost:8081/ '^[2-4][0-9][0-9]$'
wait_for MCP http://localhost:8082/health '^200$'
"${COMPOSE[@]}" ps
echo "Deployment finished."
