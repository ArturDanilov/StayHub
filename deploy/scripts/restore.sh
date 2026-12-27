#!/bin/bash
# Usage: scripts/restore.sh backups/<file>.bak
# Replaces the current database. The API is stopped during the restore.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/sql.sh

file=${1:?Usage: scripts/restore.sh backups/<file>.bak}
[[ -f $file ]] || { echo "Not found: $file" >&2; exit 1; }

read -r -p "This replaces the current StayHubDb with $file. Type 'restore' to continue: " answer
[[ $answer == restore ]] || { echo "Cancelled."; exit 1; }

inside=/tmp/restore.bak
docker compose stop stayhub-api
docker compose up -d --wait stayhub-sqlserver
trap 'docker compose exec -T -u root stayhub-sqlserver rm -f "$inside"' EXIT
docker compose cp "$file" "stayhub-sqlserver:$inside"
docker compose exec -T -u root stayhub-sqlserver chown mssql "$inside"

sql "RESTORE VERIFYONLY FROM DISK = '$inside' WITH CHECKSUM"
sql "IF DB_ID('StayHubDb') IS NOT NULL ALTER DATABASE StayHubDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
RESTORE DATABASE StayHubDb FROM DISK = '$inside' WITH REPLACE, CHECKSUM;
ALTER DATABASE StayHubDb SET MULTI_USER;"

docker compose up -d --wait
echo "Restored $file"
