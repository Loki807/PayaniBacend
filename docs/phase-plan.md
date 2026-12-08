# Phase plan

Every phase follows the same cycle: plan → build on a branch → unit and integration tests → CI green →
pull request with run instructions → review and OK from the product owner → merge → next phase.

| Phase | Scope | Repo(s) | Status |
|---|---|---|---|
| 1 | Solution setup: folders, Aspire AppHost, docker-compose (SQL Server, RabbitMQ, Redis, Seq), YARP gateway, BuildingBlocks, CI | PayaniBacend | In review |
| 2 | Identity Service (phone OTP, JWT + rotating refresh tokens, roles) and the database design for every service: ER diagrams, EF entities, migrations, SSMS scripts, seed data | PayaniBacend | Planned |
| 3 | Fleet + Trip Services; admin panel (approvals, routes, stops, trips) | PayaniBacend, PayaniWebAdmin | Planned |
| 4 | Booking + Payment Services: saga, Redis seat holds, PayHere sandbox, refunds | PayaniBacend | Planned |
| 5 | Customer Expo app: search, seat map, booking, payment, QR tickets | PayaniCustomerApp | Planned |
| 6 | Driver Expo app: trips, passenger list, QR scan, background GPS; Tracking Service | PayaniDriverApp, PayaniBacend | Planned |
| 7 | Notification Service (SMS, push, email) and the Angular SSR customer website | PayaniBacend, PayaniWebAdmin | Planned |
| 8 | Reporting, payouts, promo codes, more tests, Dockerfiles, deployment guide (VPS or Azure Container Apps) | all | Planned |

## What Phase 1 delivers

- `backend/Payani.slnx` with central package management, .NET 10, nullable and warnings-as-errors
- **BuildingBlocks**
  - `Payani.BuildingBlocks.Domain`: `Entity`, `AggregateRoot` (domain events + rowversion), audit and soft-delete interfaces, `Money` (LKR, commission %), `SriLankaTime` (UTC ⇄ Asia/Colombo), `DomainException`
  - `Payani.BuildingBlocks.Contracts`: all 14 integration events, roles, policies, claim names, shared enums
  - `Payani.BuildingBlocks.Application`: `Result`/`Error`, paging, `ICurrentUser`, FluentValidation rules for Sri Lankan phone numbers and NICs
  - `Payani.BuildingBlocks.Infrastructure`: `PayaniDbContext` base (outbox tables, conventions), auditing interceptor, SQL Server registration with retries and health check, MassTransit + RabbitMQ + EF Core transactional outbox/inbox, Redis
  - `Payani.ServiceDefaults`: Serilog + Seq, OpenTelemetry, health endpoints, service discovery, Polly resilience for HttpClients, JWT auth + role policies, token issuer, problem details, CORS, Swagger
- **API gateway** (YARP): routes for all 8 services, JWT validation, admin-only routes, per-user/IP rate limiting with a strict OTP limit, CORS, correlation ids, SignalR token support, active health checks
- **Aspire AppHost**: SQL Server with the 8 databases, RabbitMQ, Redis, Seq, generated secrets, the gateway
- **docker-compose** alternative with a database-creation job, plus a gateway Dockerfile
- **SSMS scripts**: create databases, per-service logins
- **Tests**: unit tests, gateway tests (in-memory with a fake backend), Testcontainers integration tests for SQL Server auditing/soft delete/concurrency and the RabbitMQ outbox
- **CI**: GitHub Actions build + all tests + compose validation + image build
