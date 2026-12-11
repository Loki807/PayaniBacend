#!/usr/bin/env bash
# Restores one backup folder written by backup.sh: every database and the uploaded documents.
# The services are stopped first and started again afterwards. Usage (as root):
#   ./restore.sh /var/backups/payani/2026-12-10T0215Z
set -euo pipefail

source_dir="${1:?Usage: restore.sh <backup folder>}"
[[ -d "$source_dir" ]] || { echo "No such folder: $source_dir" >&2; exit 1; }

cd "$(dirname "$0")"
set -a
# shellcheck disable=SC1091
source ./.env
set +a

compose=(docker compose -f docker-compose.prod.yml)
backup_dir="${BACKUP_DIR:-/var/backups/payani}"
apps=(caddy web admin gateway identity-api fleet-api trip-api booking-api payment-api tracking-api notification-api reporting-api)

read -r -p "This replaces ALL Payani data with $source_dir. Type RESTORE to continue: " answer
[[ "$answer" == "RESTORE" ]] || { echo "Cancelled."; exit 1; }

"${compose[@]}" stop "${apps[@]}"

for archive in "$source_dir"/*.bak.gz; do
  name="$(basename "$archive" .gz)"
  db="${name%%-*}"
  gunzip -c "$archive" > "$backup_dir/sql/$name"
  chown 10001:0 "$backup_dir/sql/$name"
  echo "Restoring $db"
  "${compose[@]}" exec -T sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -b -Q "
    IF DB_ID(N'$db') IS NOT NULL ALTER DATABASE [$db] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    RESTORE DATABASE [$db] FROM DISK = N'/var/opt/mssql/backup/$name' WITH REPLACE, CHECKSUM;
    ALTER DATABASE [$db] SET MULTI_USER;" -o /dev/null
  rm -f "$backup_dir/sql/$name"
done

if [[ -f "$source_dir/documents.tar.gz" ]]; then
  echo "Restoring documents"
  docker run --rm -v payani-prod_fleet-documents:/documents -v "$source_dir:/backup:ro" alpine:3 \
    sh -c 'find /documents -mindepth 1 -delete && tar -xzf /backup/documents.tar.gz -C / && chown -R 1654:1654 /documents'
fi

# Re-link the service logins to their database users (needed when the backup came from another server), then start.
"${compose[@]}" run --rm sqlserver-init
"${compose[@]}" up -d
echo "Restore finished."
