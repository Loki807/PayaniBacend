#!/usr/bin/env bash
# Run once after the first `up`. The databases come with the demo data used in development (test users, the
# "Yarl Express" demo operator and its schedules). This script:
#   1. gives the seeded Super Admin account YOUR phone number, so you can sign in to the admin panel;
#   2. blocks the other seven demo users (their numbers are not yours);
#   3. switches off the demo operator and its three schedules, so no demo trips are ever generated.
# The route catalogue, stops, seat layouts, prices rules and notification templates are kept.
# Safe to run again (for example to move the Super Admin to another number).
#
#   ./prepare-production.sh +94771234567
set -euo pipefail

phone="${1:?Usage: prepare-production.sh <your phone number in +94... form>}"
if [[ ! "$phone" =~ ^\+[1-9][0-9]{7,14}$ ]]; then
  echo "Give the number in international form, for example +94771234567." >&2
  exit 1
fi

cd "$(dirname "$0")"
set -a
# shellcheck disable=SC1091
source ./.env
set +a

sql() {
  docker compose -f docker-compose.prod.yml exec -T sqlserver /opt/mssql-tools18/bin/sqlcmd \
    -C -I -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -b -h -1 -W -v Phone="$phone" "$@"
}

sql -d IdentityDb -Q "
SET NOCOUNT ON;
DECLARE @superAdmin uniqueidentifier = '10000000-0000-4000-8000-000000000001';
IF EXISTS (SELECT 1 FROM [identity].Users WHERE PhoneNumber = '\$(Phone)' AND IsDeleted = 0 AND Id <> @superAdmin)
    THROW 50001, 'That phone number already belongs to another Payani account. Use another number, or ask for that account to be removed first.', 1;
UPDATE [identity].Users SET PhoneNumber = '\$(Phone)', Status = 1, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = 'prepare-production'
WHERE Id = @superAdmin;
UPDATE [identity].Users SET Status = 2, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = 'prepare-production'
WHERE Id IN ('10000000-0000-4000-8000-000000000002', '10000000-0000-4000-8000-000000000003',
             '10000000-0000-4000-8000-000000000004', '10000000-0000-4000-8000-000000000010',
             '10000000-0000-4000-8000-000000000011', '10000000-0000-4000-8000-000000000020',
             '10000000-0000-4000-8000-000000000030');
PRINT 'Super Admin phone set to \$(Phone); 7 demo users blocked.';"

sql -d TripDb -Q "
SET NOCOUNT ON;
DECLARE @demoOwner uniqueidentifier = '20000000-0000-4000-8000-000000000001';
UPDATE [trip].Schedules SET IsActive = 0, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = 'prepare-production' WHERE OwnerId = @demoOwner;
UPDATE [trip].Operators SET IsActive = 0, UpdatedAt = SYSUTCDATETIME() WHERE OwnerId = @demoOwner;
PRINT 'Demo operator and its schedules switched off.';"

echo "Done. Sign in at https://${ADMIN_DOMAIN} with $phone (the code arrives by SMS)."
