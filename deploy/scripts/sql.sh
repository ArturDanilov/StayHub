# Sourced by the other scripts. The password stays inside the container.
sql() {
  local query=$1
  shift
  docker compose exec -T stayhub-sqlserver bash -c \
    'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" exec /opt/mssql-tools18/bin/sqlcmd -C -b -U sa -Q "$@"' \
    sqlcmd "$query" "$@" </dev/null
}
