#!/usr/bin/env bash
# Nightly backup: a full .bak of each of the eight databases plus a .tar.gz of the uploaded documents,
# written to $BACKUP_DIR/<date>/, and old folders removed after $BACKUP_KEEP_DAYS days.
# Copy the backup folder off the server as well (see docs/deployment.md). Cron, as root:
#   15 2 * * *  /srv/payani/PayaniBacend/infra/deploy/backup.sh >> /var/log/payani-backup.log 2>&1
set -euo pipefail

cd "$(dirname "$0")"
set -a
# shellcheck disable=SC1091
source ./.env
set +a

compose=(docker compose -f docker-compose.prod.yml)
backup_dir="${BACKUP_DIR:-/var/backups/payani}"
keep_days="${BACKUP_KEEP_DAYS:-14}"
stamp="$(date -u +%Y-%m-%dT%H%MZ)"
target="$backup_dir/$stamp"
databases=(IdentityDb FleetDb TripDb BookingDb PaymentDb TrackingDb NotifyDb ReportDb)

mkdir -p "$target" "$backup_dir/sql"
# SQL Server (user mssql, uid 10001) writes into the mounted folder.
chown 10001:0 "$backup_dir/sql"

echo "[$(date -u +%FT%TZ)] backup to $target"
for db in "${databases[@]}"; do
  file="/var/opt/mssql/backup/$db-$stamp.bak"
  "${compose[@]}" exec -T sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -b \
    -Q "BACKUP DATABASE [$db] TO DISK = N'$file' WITH INIT, CHECKSUM" -o /dev/null
  # Express edition cannot compress backups, so gzip on the host instead.
  mv "$backup_dir/sql/$db-$stamp.bak" "$target/"
  gzip "$target/$db-$stamp.bak"
  echo "  $db done"
done

# The documents volume, read-only through a throwaway container so the Fleet service keeps running.
docker run --rm -v payani-prod_fleet-documents:/documents:ro -v "$target:/backup" alpine:3 \
  tar -czf /backup/documents.tar.gz -C / documents
echo "  documents done"

find "$backup_dir" -mindepth 1 -maxdepth 1 -type d -name '20*' -mtime "+$keep_days" -exec rm -rf {} +
echo "[$(date -u +%FT%TZ)] backup finished ($(du -sh "$target" | cut -f1))"
