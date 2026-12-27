#!/bin/bash
# Usage: scripts/deploy.sh <image-tag> [--no-pull]
# Backs up the database, migrates it and starts the given version.
set -euo pipefail
cd "$(dirname "$0")/.."

tag=${1:?Usage: scripts/deploy.sh <image-tag> [--no-pull]}
[[ $tag =~ ^[A-Za-z0-9_][A-Za-z0-9._-]*$ ]] || { echo "Invalid tag: $tag" >&2; exit 1; }
[[ -f .env ]] || { echo "Run scripts/init-env.sh first." >&2; exit 1; }

previous=$(sed -n 's/^STAYHUB_TAG=//p' .env)
export STAYHUB_TAG=$tag

if [[ ${2:-} != --no-pull ]]; then
  docker compose --profile tools pull
fi

docker compose up -d --wait stayhub-sqlserver
scripts/backup.sh --if-exists
docker compose run --rm stayhub-migrate
docker compose up -d --wait

# Record the version only after it is healthy, so plain compose commands keep using it.
sed "s/^STAYHUB_TAG=.*/STAYHUB_TAG=$tag/" .env > .env.new
chmod 600 .env.new
mv .env.new .env

echo "Running $tag (previous: ${previous:-none})."
