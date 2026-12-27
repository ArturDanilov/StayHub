#!/bin/bash
# Creates .env with random secrets. Refuses to replace an existing file, because
# SQL Server keeps the password it was first started with.
set -euo pipefail
umask 077
cd "$(dirname "$0")/.."

if [[ -e .env ]]; then
  echo ".env already exists, nothing changed." >&2
  exit 1
fi

# The prefix satisfies the SQL Server password complexity rules.
cat > .env <<ENV
STAYHUB_TAG=
STAYHUB_API_PORT=5080
MSSQL_SA_PASSWORD=Sh1_$(openssl rand -hex 20)
JWT_KEY=$(openssl rand -hex 32)
ADMIN_PASSWORD=Sh1_$(openssl rand -hex 10)
ENV

echo "Created $PWD/.env. The first login is admin with ADMIN_PASSWORD from that file."
