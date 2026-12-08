# Setup and run guide (Phases 1–2)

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
demo trips, and exits ("Finished" in the dashboard). Identity Service (http://localhost:5101) starts after it, and the
gateway (http://localhost:5100) after Identity.

## 3. Run with docker-compose (alternative)

```bash
cd infra
cp .env.example .env        # edit the passwords and the JWT key
docker compose up -d        # SQL Server, RabbitMQ, Redis, Seq; sqlserver-init creates the 8 databases
docker compose ps
```

Then either run everything in containers:

```bash
docker compose --profile app up -d --build   # dbmigrator (runs once), identity-api :5101, gateway :5100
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

Every user also has the Customer role. Swagger for Identity: http://localhost:5101/swagger.

| UI | URL | Login |
|---|---|---|
| Aspire dashboard | http://localhost:15100 | token link in the console |
| Seq logs | http://localhost:5341 | none (local only) |
| RabbitMQ | http://localhost:15672 | `payani` / your RabbitMQ password |
| SSMS | `localhost,1433` | `sa` / your SQL password, tick *Trust server certificate* |

The database design, ER diagrams and SSMS scripts are described in [database.md](database.md).

## 5. Tests

```bash
cd backend
dotnet build Payani.slnx
dotnet test --project tests/Payani.BuildingBlocks.Tests             # 42 unit tests
dotnet test --project tests/Payani.ApiGateway.Tests                 # 19 gateway tests (no Docker needed)
dotnet test --project tests/Payani.Services.Domain.Tests            # 40 domain tests for every service
dotnet test --project tests/Payani.BuildingBlocks.IntegrationTests  # 6 tests, Docker (SQL Server + RabbitMQ)
dotnet test --project tests/Payani.Persistence.IntegrationTests     # 23 tests, Docker: all 8 databases, seed, constraints
dotnet test --project tests/Payani.Identity.IntegrationTests        # 13 tests, Docker: the Identity API end to end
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
| Identity does not start under Aspire | Open the `dbmigrator` logs in the dashboard: Identity waits until the migrator finishes without errors |
| `Login failed for user 'sa'` after changing the Aspire SQL password | The data volume keeps the old password: `docker volume rm payani-sqlserver-data` (deletes the data) |
