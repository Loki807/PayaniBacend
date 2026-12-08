# Setup and run guide (Phases 1–3)

## 1. Install

| Tool | Version | Check |
|---|---|---|
| .NET SDK | 10.0.100 or later | `dotnet --version` |
| Docker Desktop (Windows/macOS) or Docker Engine (Linux) | recent | `docker info` |
| SSMS (optional) | 20+ | |
| Aspire CLI (optional) | 13+ | `aspire --version` |

## 2. Run with Aspire (recommended)

```bash
cd backend
dotnet run --project src/Payani.AppHost
```

The console prints a link to the **Aspire dashboard** (http://localhost:15100 with a login token).
On first run Aspire generates these secrets and saves them in your user profile (`~/.aspire/secrets/payani-apphost-*/Development.json`, under `%USERPROFILE%\.aspire\secrets` on Windows), so they stay the same
on every run:

| Parameter | Used for |
|---|---|
| `sqlserver-password` | SQL Server `sa` password (shown in the dashboard under the sqlserver resource, for SSMS) |
| `rabbitmq-password` | RabbitMQ password (user `payani`) |
| `jwt-signing-key` | 64 random characters, passed to the gateway and every service |

To use your own values instead (do this before the first run, or delete the containers' volumes afterwards):

```bash
cd backend/src/Payani.AppHost
dotnet user-secrets set "Parameters:sqlserver-password" "Your_Strong#Passw0rd"
dotnet user-secrets set "Parameters:rabbitmq-password" "Your_Rabbit_Passw0rd"
dotnet user-secrets list
```

Aspire starts SQL Server (with IdentityDb … ReportDb), RabbitMQ, Redis and Seq as containers (persistent, so they
survive restarts). Then the **dbmigrator** applies every database's migrations and seed data and creates 14 days of
demo trips, and exits ("Finished" in the dashboard). Identity (http://localhost:5101), Fleet (http://localhost:5102)
and Trip (http://localhost:5103) start after it, and the gateway (http://localhost:5100) after them.

### Admin panel

In a second terminal, from the PayaniWebAdmin repo:

```bash
npm ci
npm start                    # http://localhost:4300, talks to the gateway on 5100
```

Sign in with **+94770000001** (SuperAdmin) and code **123456**. The other admin numbers below show what each role
can do. Set `PRIMEUI_LICENSE_KEY` to hide PrimeNG's licence notice (see that repo's README).

## 3. Run with docker-compose (alternative)

```bash
cd infra
cp .env.example .env        # edit the passwords and the JWT key
docker compose up -d        # SQL Server, RabbitMQ, Redis, Seq; sqlserver-init creates the 8 databases
docker compose ps
```

Then either run everything in containers:

```bash
docker compose --profile app up -d --build   # dbmigrator (runs once), identity :5101, fleet :5102, trip :5103, gateway :5100
```

or run the migrator, Identity and the gateway from the CLI or your IDE (set the same JWT key in both):

```bash
cd backend
export SQLPW='<MSSQL_SA_PASSWORD from infra/.env>'
for db in identitydb:IdentityDb fleetdb:FleetDb tripdb:TripDb bookingdb:BookingDb paymentdb:PaymentDb trackingdb:TrackingDb notifydb:NotifyDb reportdb:ReportDb; do
  export ConnectionStrings__${db%%:*}="Server=localhost,1433;Database=${db##*:};User Id=sa;Password=$SQLPW;TrustServerCertificate=True"
done
DOTNET_ENVIRONMENT=Development dotnet run --project src/Tools/Payani.DbMigrator

dotnet user-secrets set "Jwt:SigningKey" "<JWT_SIGNING_KEY from infra/.env>" --project src/Services/Identity/Payani.Identity.Api
dotnet user-secrets set "ConnectionStrings:identitydb" "$ConnectionStrings__identitydb" --project src/Services/Identity/Payani.Identity.Api
dotnet user-secrets set "ConnectionStrings:rabbitmq" "amqp://payani:<RABBITMQ_PASSWORD>@localhost:5672" --project src/Services/Identity/Payani.Identity.Api
dotnet user-secrets set "ConnectionStrings:redis" "localhost:6379" --project src/Services/Identity/Payani.Identity.Api
dotnet run --project src/Services/Identity/Payani.Identity.Api        # http://localhost:5101/swagger

# Fleet and Trip: the same four settings, with fleetdb / tripdb
for svc in Fleet:fleetdb Trip:tripdb; do
  p=src/Services/${svc%%:*}/Payani.${svc%%:*}.Api
  dotnet user-secrets set "Jwt:SigningKey" "<JWT_SIGNING_KEY from infra/.env>" --project $p
  dotnet user-secrets set "ConnectionStrings:${svc##*:}" "$(printenv ConnectionStrings__${svc##*:})" --project $p
  dotnet user-secrets set "ConnectionStrings:rabbitmq" "amqp://payani:<RABBITMQ_PASSWORD>@localhost:5672" --project $p
  dotnet user-secrets set "ConnectionStrings:redis" "localhost:6379" --project $p
done
dotnet run --project src/Services/Fleet/Payani.Fleet.Api            # http://localhost:5102/swagger
dotnet run --project src/Services/Trip/Payani.Trip.Api              # http://localhost:5103/swagger, /hangfire

dotnet user-secrets set "Jwt:SigningKey" "<JWT_SIGNING_KEY from infra/.env>" --project src/ApiGateway/Payani.ApiGateway
dotnet run --project src/ApiGateway/Payani.ApiGateway                # http://localhost:5100
```

Stop: `docker compose down` (add `-v` to delete the data volumes).

## 4. Check that it works

```bash
curl http://localhost:5100/health/live            # {"status":"Healthy"...}
curl http://localhost:5100/gateway/info           # every route, its service and its auth policy
curl -i http://localhost:5100/api/identity/me     # 401: a token is needed
```

### Sign in with a test user

In Development every seeded number accepts the code **123456** (`Otp:EnableTestNumbers`, never on in production):

```bash
G=http://localhost:5100
CHALLENGE=$(curl -s -X POST $G/api/identity/auth/otp/request -H 'Content-Type: application/json' \
  -d '{"phoneNumber":"0770000010"}' | jq -r .challengeId)
curl -s -X POST $G/api/identity/auth/otp/verify -H 'Content-Type: application/json' \
  -d "{\"challengeId\":\"$CHALLENGE\",\"code\":\"123456\"}" | tee /tmp/login.json | jq .user
TOKEN=$(jq -r .accessToken /tmp/login.json)
curl -s $G/api/identity/me -H "Authorization: Bearer $TOKEN" | jq
curl -s -X POST $G/api/identity/auth/refresh -H 'Content-Type: application/json' \
  -d "{\"refreshToken\":\"$(jq -r .refreshToken /tmp/login.json)\"}" | jq .accessTokenExpiresAt
```

Local numbers (`0770000010`) and E.164 (`+94770000010`) both work. Any other number gets a real random code: in
Development it is written to the log (Seq: search `DEV OTP`), since the SMS provider arrives in Phase 7.

| Phone | User | Roles |
|---|---|---|
| +94770000001 | Payani Super Admin | SuperAdmin |
| +94770000002 | Operations Team | Operations |
| +94770000003 | Finance Team | Finance |
| +94770000004 | Support Team | Support |
| +94770000010 | Demo Customer (Tamil) | Customer |
| +447700900011 | Demo Diaspora Customer (UK number) | Customer |
| +94770000020 | Demo Owner (Yarl Express) | Owner |
| +94770000030 | Demo Driver | Driver |

Every user also has the Customer role. Swagger: Identity http://localhost:5101/swagger, Fleet
http://localhost:5102/swagger, Trip http://localhost:5103/swagger.

### Try Fleet and Trip

```bash
# public search, Jaffna to Colombo tomorrow (stops are searched by id)
JAF=$(curl -s $G/api/trip/stops | jq -r '.[] | select(.code=="JAF").id')
CMB=$(curl -s $G/api/trip/stops | jq -r '.[] | select(.code=="CMB").id')
curl -s "$G/api/trip/search?fromStopId=$JAF&toStopId=$CMB&date=$(date -d tomorrow +%F)" | jq '.[0] | {routeName, departureLocal, fare}'
# as the owner: sign in with 0770000020 like above and keep the token in OWNER_TOKEN
curl -s $G/api/fleet/owners/me -H "Authorization: Bearer $OWNER_TOKEN" | jq .status
curl -s $G/api/trip/owner/schedules -H "Authorization: Bearer $OWNER_TOKEN" | jq '.items | length'
```

| Admin role | In the admin panel |
|---|---|
| SuperAdmin | everything, including admin roles and the audit log |
| Operations | approvals, stops, routes, layouts, schedules, trips, blocking users |
| Finance | price rules, booking fees, refund policies (reads the rest of pricing) |
| Support | reads approvals, network, trips and users |

| UI | URL | Login |
|---|---|---|
| Aspire dashboard | http://localhost:15100 | token link in the console |
| Seq logs | http://localhost:5341 | none (local only) |
| RabbitMQ | http://localhost:15672 | `payani` / your RabbitMQ password |
| SSMS | `localhost,1433` | `sa` / your SQL password, tick *Trust server certificate* |
| Admin panel | http://localhost:4300 | +94770000001, code 123456 |
| Hangfire (trip jobs) | http://localhost:5103/hangfire | Development only |

The database design, ER diagrams and SSMS scripts are described in [database.md](database.md).

## 5. Tests

```bash
cd backend
dotnet build Payani.slnx
dotnet test --project tests/Payani.BuildingBlocks.Tests             # 42 unit tests
dotnet test --project tests/Payani.ApiGateway.Tests                 # 19 gateway tests (no Docker needed)
dotnet test --project tests/Payani.Services.Domain.Tests            # 53 domain tests for every service
dotnet test --project tests/Payani.BuildingBlocks.IntegrationTests  # 6 tests, Docker (SQL Server + RabbitMQ)
dotnet test --project tests/Payani.Persistence.IntegrationTests     # 23 tests, Docker: all 8 databases, seed, constraints
dotnet test --project tests/Payani.Identity.IntegrationTests        # 13 tests, Docker: the Identity API end to end
dotnet test --project tests/Payani.Fleet.IntegrationTests           # 5 tests, Docker: onboarding and approvals
dotnet test --project tests/Payani.Trip.IntegrationTests            # 18 tests, Docker: search, owner trips, admin
```

The repository opts in to Microsoft Testing Platform in `backend/global.json`, so use `dotnet test --project …`
(or `--solution Payani.slnx` to run everything).

## 6. Troubleshooting

| Problem | Fix |
|---|---|
| `Jwt:SigningKey must be at least 32 bytes` on start | Set the key with user-secrets (above) or `Jwt__SigningKey` |
| Port 1433/5672/6379/5341 already in use | Stop the other stack: Aspire and docker-compose use the same ports |
| SQL Server container exits at once | The `sa` password is too weak: 8+ characters with upper, lower, digit and symbol |
| SSMS: "certificate chain was issued by an authority that is not trusted" | Tick *Trust server certificate* |
| Integration tests fail with Docker errors | Start Docker; on first run the SQL Server image (about 1.5 GB) is downloaded |
| `otp.throttled` when asking for a code | Wait 60 seconds between codes for the same number (5 per hour). The gateway also allows 10 OTP calls per 5 minutes per IP |
| Admin panel shows "Invalid PrimeUI License" | Set `PRIMEUI_LICENSE_KEY` before `npm start` (PayaniWebAdmin README) |
| No trips in search | Trips are made 30 days ahead at 01:30; make them now in the admin panel (Trips → Make trips) |
| Identity does not start under Aspire | Open the `dbmigrator` logs in the dashboard: Identity waits until the migrator finishes without errors |
| `Login failed for user 'sa'` after changing the Aspire SQL password | The data volume keeps the old password: `docker volume rm payani-sqlserver-data` (deletes the data) |
