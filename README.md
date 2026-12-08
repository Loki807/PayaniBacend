# Payani backend

Payani is a bus, van and airport-transfer booking platform for Sri Lanka (Jaffna ⇄ Colombo first).
This repository holds the **backend microservices**, the **local infrastructure** and the **documentation**.
The apps live in their own repositories:

| Repository | Contents |
|---|---|
| PayaniBacend (this one) | `backend/` .NET 10 microservices, `infra/` docker-compose + SQL scripts, `docs/` |
| PayaniCustomerApp | Customer app (React Native Expo) |
| PayaniDriverApp | Driver/Owner app (React Native Expo) |
| PayaniWebAdmin | Angular workspace: `payani-web` (SSR customer site) and `payani-admin` (PrimeNG admin panel) |

## Quick start

Requirements: .NET SDK 10.0.100+, Docker Desktop (or Docker Engine), optionally the Aspire CLI.

```bash
# Option A: Aspire (recommended) starts SQL Server, RabbitMQ, Redis, Seq and the gateway, with a dashboard
cd backend
dotnet run --project src/Payani.AppHost

# Option B: docker-compose for the infrastructure, gateway run from the IDE or CLI
cd infra && cp .env.example .env    # edit passwords
docker compose up -d
cd ../backend
dotnet user-secrets set "Jwt:SigningKey" "$(openssl rand -base64 48)" --project src/ApiGateway/Payani.ApiGateway
dotnet run --project src/ApiGateway/Payani.ApiGateway
```

Then open http://localhost:5100/gateway/info. Full guide: [docs/setup.md](docs/setup.md).

## Documentation

- [Architecture](docs/architecture.md): services, events, booking saga, conventions
- [Setup and run guide](docs/setup.md): commands, ports, test tokens, troubleshooting
- [Ports](docs/ports.md)
- [Phase plan](docs/phase-plan.md)
- [SQL scripts for SSMS](infra/sql/README.md)

## Tests

```bash
cd backend
dotnet test --project tests/Payani.BuildingBlocks.Tests          # unit tests
dotnet test --project tests/Payani.ApiGateway.Tests              # gateway routing, auth, CORS, rate limits
dotnet test --project tests/Payani.BuildingBlocks.IntegrationTests  # needs Docker: SQL Server + RabbitMQ via Testcontainers
```
