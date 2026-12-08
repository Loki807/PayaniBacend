# Setup and run guide (Phase 1)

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
On first run Aspire generates these secrets and saves them in the AppHost's user-secrets, so they stay the same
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
dotnet user-secrets set "Parameters:rabbitmq-password" "Your_Rabbit#Passw0rd"
dotnet user-secrets list
```

Aspire starts SQL Server (with IdentityDb … ReportDb), RabbitMQ, Redis and Seq as containers (persistent, so they
survive restarts) and the gateway on http://localhost:5100.

## 3. Run with docker-compose (alternative)

```bash
cd infra
cp .env.example .env        # edit the passwords and the JWT key
docker compose up -d        # SQL Server, RabbitMQ, Redis, Seq; sqlserver-init creates the 8 databases
docker compose ps
```

Then run the gateway from the CLI or your IDE:

```bash
cd backend
dotnet user-secrets set "Jwt:SigningKey" "<same value as JWT_SIGNING_KEY in infra/.env>" --project src/ApiGateway/Payani.ApiGateway
dotnet run --project src/ApiGateway/Payani.ApiGateway
```

or as a container: `docker compose --profile app up -d --build` (gateway on http://localhost:5100).

Stop: `docker compose down` (add `-v` to delete the data volumes).

## 4. Check that it works

```bash
curl http://localhost:5100/health/live            # {"status":"Healthy"...}
curl http://localhost:5100/health                 # JSON report of all checks
curl http://localhost:5100/gateway/info           # every route, its service and its auth policy
curl -i http://localhost:5100/gateway/me          # 401: a token is needed
curl -i http://localhost:5100/api/booking/my      # 401 at the gateway
curl -i http://localhost:5100/api/trip/search     # 502/503: Trip Service arrives in Phase 3
```

| UI | URL | Login |
|---|---|---|
| Aspire dashboard | http://localhost:15100 | token link in the console |
| Seq logs | http://localhost:5341 | none (local only) |
| RabbitMQ | http://localhost:15672 | `payani` / your RabbitMQ password |
| SSMS | `localhost,1433` | `sa` / your SQL password, tick *Trust server certificate* |

### Test users and tokens

Real users arrive with Identity Service in Phase 2 (seeded: a SuperAdmin, a demo owner with a driver, and a
customer). Until then the tests create tokens with `IJwtTokenIssuer`; see
`backend/tests/Payani.ApiGateway.Tests/GatewayTests.cs` for examples of every role.

## 5. Tests

```bash
cd backend
dotnet build Payani.slnx
dotnet test --project tests/Payani.BuildingBlocks.Tests            # 42 unit tests
dotnet test --project tests/Payani.ApiGateway.Tests                # 18 gateway tests (no Docker needed)
dotnet test --project tests/Payani.BuildingBlocks.IntegrationTests # 6 tests, Docker needed (SQL Server + RabbitMQ)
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
