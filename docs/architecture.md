# Payani architecture

## Overview

```mermaid
flowchart LR
    subgraph Clients
        CA[Customer app<br/>Expo]
        DA[Driver/Owner app<br/>Expo]
        WEB[Customer website<br/>Angular SSR]
        ADM[Admin panel<br/>Angular + PrimeNG]
    end

    CA & DA & WEB & ADM -->|HTTPS + JWT| GW[API gateway<br/>YARP]

    GW --> ID[Identity] & FL[Fleet] & TR[Trip] & BK[Booking] & PY[Payment] & TK[Tracking] & NT[Notification] & RP[Reporting]

    ID --- IDDB[(IdentityDb)]
    FL --- FLDB[(FleetDb)]
    TR --- TRDB[(TripDb)]
    BK --- BKDB[(BookingDb)]
    PY --- PYDB[(PaymentDb)]
    TK --- TKDB[(TrackingDb)]
    NT --- NTDB[(NotifyDb)]
    RP --- RPDB[(ReportDb)]

    ID & FL & TR & BK & PY & TK & NT & RP <-->|events via outbox| MQ{{RabbitMQ<br/>MassTransit}}
    BK & TK & ID --- RD[(Redis<br/>holds, cache, backplane)]
    PY <-->|checkout + notify webhook| PH[PayHere]
    NT --> SMS[SMS gateway] & FCM[Firebase push] & MAIL[Email]
```

- **One entry point.** Apps only call the gateway (port 5100 locally). The gateway checks the JWT, applies rate
  limits and CORS, adds an `X-Correlation-Id`, and forwards to the service. Services check the JWT again.
- **Database per service.** One SQL Server instance, eight databases. A service never reads another service's
  database; it keeps its own copy of what it needs, updated from events (for example Booking keeps a trip's
  departure time and seat count from `TripCreated`).
- **Events over RabbitMQ.** MassTransit with the **transactional outbox**: an event is stored in the service's own
  database in the same transaction as the business change, then delivered by a background worker. Consumers use
  an **inbox** so a redelivered message is processed once.

## Services

| Service | Owns | Main events published |
|---|---|---|
| Identity | users, phone OTP, refresh tokens, saved passengers, admin users and roles, admin audit log | UserRegistered |
| Fleet | owners, vehicles, drivers, documents, approvals | OwnerApproved, OwnerSuspended, VehicleApproved, VehicleSuspended, DriverApproved |
| Trip | routes, stops, pickup points, schedules, trips, seat layouts, pricing rules, booking fee, airport transfer rates, cancellation policy; read copies of approved operators, vehicles and drivers; nightly trip generation (Hangfire) | TripCreated, TripCancelled |
| Booking | trip seat inventory, seat holds, bookings, passengers, cancellations, QR tickets, private hire requests and quotes, reviews, promo codes, support tickets | SeatsHeld, BookingCreated, BookingConfirmed, BookingCancelled |
| Payment | PayHere checkout + webhook, refunds, commission rates, payment settings (cash on/off), owner ledger and payouts | PaymentSucceeded, PaymentFailed, RefundIssued |
| Tracking | live GPS (SignalR hub, Redis backplane), trip status, location history | TripStarted, TripCompleted |
| Notification | SMS, push, email; templates in Tamil, English and Sinhala; device tokens; campaigns | (consumes events) |
| Reporting (Phase 8) | read models for admin reports (booking facts, daily sales) | (consumes events) |

The tables of each database are in [database.md](database.md). A tool, `Payani.DbMigrator`, applies every database's
migrations and seed data before the services start (Aspire and docker-compose run it for you).

Each service uses Clean Architecture:

```
Services/Booking/
  Payani.Booking.Api             minimal API endpoints, auth policies, Swagger, Program.cs
  Payani.Booking.Application     use cases, validators, ports (interfaces), DTOs
  Payani.Booking.Domain          aggregates, value objects, domain rules (no framework references)
  Payani.Booking.Infrastructure  EF Core DbContext + migrations, consumers, Redis, external clients
```

Dependencies point inwards: Api → Application → Domain; Infrastructure → Application.

## Booking saga (the most important flow)

```mermaid
sequenceDiagram
    autonumber
    participant C as Customer app
    participant B as Booking
    participant R as Redis
    participant P as Payment
    participant PH as PayHere
    participant N as Notification

    C->>B: Hold seats A1, A2 on trip T
    B->>R: SET hold:T:A1, hold:T:A2 NX EX 600
    B-->>C: Hold id, expires in 10 min
    C->>B: Passenger details, pickup, pay with PayHere
    B->>B: Booking (Pending) + BookingCreated (outbox)
    B-->>C: Checkout data
    C->>PH: Pay
    PH->>P: notify webhook (signed)
    P->>P: Verify md5sig, idempotent on order id
    P-->>B: PaymentSucceeded
    B->>B: Confirm seats (unique TripId+SeatNo), BookingConfirmed
    B->>R: Delete holds
    B-->>N: BookingConfirmed
    N-->>C: SMS + push + QR ticket
    Note over B,P: PaymentFailed or hold expiry (Hangfire job) → release seats, BookingCancelled
```

Double booking is prevented three ways: the Redis hold (`SET NX` with a 10-minute expiry), a unique index on
`(TripId, SeatNo)` for confirmed seats, and optimistic concurrency (`rowversion`) on the trip's seat inventory.

## Integration events

All events live in `Payani.BuildingBlocks.Contracts.Events` and inherit `IntegrationEvent`
(`EventId`, `OccurredAtUtc`, `CorrelationId`):

UserRegistered, OwnerApproved, OwnerSuspended, VehicleApproved, VehicleSuspended, DriverApproved, TripCreated, TripCancelled, SeatsHeld, BookingCreated,
PaymentSucceeded, PaymentFailed, BookingConfirmed, BookingCancelled, RefundIssued, TripStarted, TripCompleted.

Rules: events are immutable records; add fields, never rename or remove them (old consumers must keep working).

## Security

- Phone OTP login issues a **JWT access token (15 minutes)** and a **rotating refresh token (30 days)**.
  Claims: `sub`, `role` (one or more), `phone_number`, `lang`, and `owner_id` / `driver_id` for fleet users.
- Roles: Customer, Owner, Driver, SuperAdmin, Operations, Finance, Support. Policies are in `PayaniPolicies`.
- The gateway rejects anonymous calls to protected services and non-admins on `/api/*/admin/*`.
  Services check again and also check **ownership** (an owner only sees their own vehicles and trips, using `owner_id`).
- Rate limits: 120 requests/minute per user (or IP when anonymous); 5 OTP requests per 5 minutes per IP at the
  gateway, plus a per-phone limit in Identity Service (Phase 2).
- Secrets come from user-secrets or environment variables only. The Aspire AppHost generates the SQL Server, RabbitMQ
  and JWT secrets on first run and keeps them in its user-secrets.
- PayHere webhooks: signature (`md5sig`) verification and idempotent handling (Phase 4).

## Conventions (from BuildingBlocks)

| Concern | How |
|---|---|
| Ids | `Guid` |
| Times | Stored as UTC `datetime2`; converted to Asia/Colombo with `SriLankaTime` for display |
| Money | `Money` value object, LKR, 2 decimals; commission via `Money.Percentage` |
| Audit | `CreatedAt/By`, `UpdatedAt/By` filled by `AuditingInterceptor` |
| Soft delete | `IsDeleted/DeletedAt/DeletedBy`; deletes become updates; a global query filter hides deleted rows |
| Concurrency | `RowVersion` (`rowversion`) on every aggregate root |
| Errors | `Result<T>` + `Error` in application code; RFC 7807 problem details over HTTP (400, 401, 403, 404, 409, 422, 429, 500) |
| Validation | FluentValidation; `PayaniRules` for phone numbers (E.164, +94) and NICs |
| Logging | Serilog to console and Seq, enriched with service name and correlation id |
| Tracing | OpenTelemetry (ASP.NET Core, HttpClient, MassTransit, YARP) to the Aspire dashboard |
| Health | `/health/live`, `/health/ready`, `/health` (JSON) on every service |
| Resilience | Standard Polly pipeline (retry, timeout, circuit breaker) on every HttpClient; EF Core retry on transient SQL errors; MassTransit exponential retry |
| API docs | Swagger UI at `/swagger` on every service (Development) |

## Technology choices

| Choice | Why |
|---|---|
| .NET 10 (LTS), Aspire 17 | Current LTS; Aspire gives one-command local orchestration and a dashboard |
| YARP 2.3 | Microsoft-supported reverse proxy, configured in JSON, works with Aspire service discovery |
| MassTransit **8.x** | v9 needs a paid licence; v8 is Apache-2.0 and has the EF Core outbox and RabbitMQ transport |
| SQL Server 2022 Developer | As requested; manageable with SSMS |
| Redis 8 | Seat holds with expiry, cache, SignalR backplane |
| Seq | Simple structured log search for a small team |
