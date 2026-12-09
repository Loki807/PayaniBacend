# Phase plan

Every phase follows the same cycle: plan → build on a branch → unit and integration tests → CI green →
pull request with run instructions → review and OK from the product owner → merge → next phase.

| Phase | Scope | Repo(s) | Status |
|---|---|---|---|
| 1 | Solution setup: folders, Aspire AppHost, docker-compose (SQL Server, RabbitMQ, Redis, Seq), YARP gateway, BuildingBlocks, CI | PayaniBacend | Done |
| 2 | Identity Service (phone OTP, JWT + rotating refresh tokens, roles) and the database design for every service: ER diagrams, EF entities, migrations, SSMS scripts, seed data | PayaniBacend | Done |
| 3 | Fleet + Trip Services; admin panel (approvals, routes, stops, trips) | PayaniBacend, PayaniWebAdmin | In review |
| 4 | Booking + Payment Services: saga, Redis seat holds, PayHere sandbox, refunds | PayaniBacend | Planned |
| 5 | Customer Expo app: search, seat map, booking, payment, QR tickets | PayaniCustomerApp | Planned |
| 6 | Driver Expo app: trips, passenger list, QR scan, background GPS; Tracking Service | PayaniDriverApp, PayaniBacend | Planned |
| 7 | Notification Service (SMS, push, email) and the Angular SSR customer website | PayaniBacend, PayaniWebAdmin | Planned |
| 8 | Reporting, payouts, promo codes, more tests, Dockerfiles, deployment guide (VPS or Azure Container Apps) | all | Planned |

## What Phase 3 delivers

- **Fleet Service** (`/api/fleet`, port 5102)
  - Owner onboarding: business profile (individual or company, NIC or business registration), bank account, documents (NIC, registration, route permit, insurance, revenue licence, driving licence, photos) stored on disk under `DocumentStorage:RootPath`
  - Vehicles (Sri Lankan plate format, type, seats, A/C, permit) and drivers (licence, expiry) per owner
  - Admin review queue: approve, reject (with reason) and suspend owners, vehicles and drivers; accept or reject each document; documents expiring in 30 days
  - Publishes `OwnerApproved`, `OwnerSuspended`, `VehicleApproved`, `VehicleSuspended` and `DriverApproved` through the outbox
- **Trip Service** (`/api/trip`, port 5103)
  - Public catalogue: stops and routes in ta/en/si, segment search (any stop to any later stop on a route, by service date), trip detail with stop times, pickup points, seat layout and segment fares, airport-transfer quotes
  - Owners: schedules (route, vehicle, layout, days, departure time, price, default driver), trips (price, driver, segment fares, cancel), transfer rates
  - Admin: stops and pickup points, routes and their stop order, seat layouts, every schedule and trip, cancel trips, make trips on demand, price rules, booking fees, refund policies
  - Trip generator: makes trips from active schedules 30 days ahead, every night at 01:30 Sri Lanka time (Hangfire, schema `hangfire` in TripDb; dashboard at http://localhost:5103/hangfire in Development); skips suspended operators and vehicles
  - Keeps read copies of approved operators, vehicles and drivers from Fleet events; publishes `TripCreated` and `TripCancelled`
- **Admin panel** (PayaniWebAdmin repo, http://localhost:4300): Angular 22 + PrimeNG in English, Tamil and Sinhala; phone sign-in, role-based menu; approvals, network, operations, pricing, users and audit log (see that repo's README)
- **OpenAPI**: short schema names, readable operation ids and enum names, so NSwag clients are clean
- **Tests**: 5 Fleet API tests and 18 Trip API tests on SQL Server; 13 more domain tests (fares, segment times); admin panel unit tests
- **CI and compose**: Fleet and Trip images and integration tests; `fleet-api` and `trip-api` in docker-compose

## What Phase 2 delivers

- **Identity Service** (`/api/identity`, port 5101)
  - Phone sign-in with a 6-digit SMS code: hashed codes, 5-minute expiry, 5 tries, 60 s between codes and 5 per hour per number (Redis), Sri Lankan local numbers normalised to +94, diaspora numbers accepted
  - JWT access tokens (15 min) with `sub`, `role`, `phone_number`, `lang`, `owner_id`, `driver_id`; refresh tokens (30 days) that rotate on every use, with reuse detection that signs out the whole login
  - Profile (name, e-mail, language ta/en/si) and up to 10 saved passengers
  - Admin: search users, set admin roles (SuperAdmin only), block and unblock (Operations), audit log of admin actions
  - Publishes `UserRegistered` through the outbox; consumes `OwnerApproved` to give the Owner role
  - Dev-only test numbers with code 123456; SMS sender logs the code until Phase 7
- **Database design for all eight services**: EF Core entities and configurations, one `InitialCreate` migration per database, seed data (users, owner, vehicles, towns with Tamil and Sinhala names, routes, schedules, layouts, cancellation policy, booking fee, transfer rates, promo code, commission, notification templates in three languages)
- **Payani.DbMigrator**: migrates and seeds all databases and creates demo trips with seat inventory; run by Aspire and docker-compose before the services; also writes the ER diagrams
- **SSMS scripts**: `infra/sql/<service>/all-migrations.sql`, idempotent, regenerated by `infra/sql/generate-scripts.sh`
- **Docs**: [database.md](database.md) (design, rules, seed) and [database-er.md](database-er.md) (generated ER diagrams)
- **Gateway**: OTP limit applies only to `/auth/otp/*`, so token refresh is not counted
- **Tests**: 40 domain tests; 23 database tests (all migrations on SQL Server, UTF-8 collation, seed, no double-sold seat, PayHere notification idempotency, soft delete); 13 Identity API tests on SQL Server + Redis
- **CI**: runs the new tests, checks that SQL scripts and ER diagrams match the migrations, builds the Identity and migrator images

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
