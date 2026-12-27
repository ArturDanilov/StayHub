#!/bin/bash
# Usage: scripts/backup.sh [--if-exists]
# Writes a checked backup to backups/ and deletes backups older than 14 days.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."
source scripts/sql.sh

exists=$(sql "SET NOCOUNT ON; SELECT COUNT(*) FROM sys.databases WHERE name = 'StayHubDb'" -h -1 | tr -d '[:space:]')
if [[ $exists != 1 ]]; then
  [[ ${1:-} == --if-exists ]] && { echo "No database yet, backup skipped."; exit 0; }
  echo "Database StayHubDb does not exist." >&2
  exit 1
fi

name="stayhub-$(date -u +%Y%m%dT%H%M%SZ).bak"
inside="/tmp/$name"
mkdir -p backups
trap 'docker compose exec -T stayhub-sqlserver rm -f "$inside"; rm -f "backups/.$name"' EXIT

sql "BACKUP DATABASE StayHubDb TO DISK = '$inside' WITH COPY_ONLY, COMPRESSION, CHECKSUM, INIT"
sql "RESTORE VERIFYONLY FROM DISK = '$inside' WITH CHECKSUM"

docker compose cp "stayhub-sqlserver:$inside" "backups/.$name"
chmod 600 "backups/.$name"
mv "backups/.$name" "backups/$name"

find backups -maxdepth 1 -type f -name 'stayhub-*.bak' -mtime +13 -delete
echo "Saved backups/$name"
