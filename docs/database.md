# Payani database design

Eight SQL Server databases, one per service. A service only ever opens its own database; anything it needs from
another service arrives as an integration event (RabbitMQ) and is kept as a local copy, or is fetched over HTTP.
The table-level diagrams are generated from the EF Core model: see [database-er.md](database-er.md).

| Database | Schema | Service | Tables |
|---|---|---|---|
| IdentityDb | `identity` | Identity | Users, UserRoles, SavedPassengers, OtpChallenges, RefreshTokens, AuditLog |
| FleetDb | `fleet` | Fleet | Owners (with bank account), Vehicles, Drivers, Documents |
| TripDb | `trip` | Trip | Stops, PickupPoints, Routes, RouteStops, SeatLayouts, LayoutSeats, Schedules, Trips, TripFares, PricingRules, BookingFeeRules, TransferRates, CancellationPolicies, CancellationPolicyRules; read copies from Fleet events: Operators, FleetVehicles, FleetDrivers; Hangfire job tables in schema `hangfire` |
| BookingDb | `booking` | Booking | TripInventory, Bookings, BookingPassengers, BookedSeats, Tickets, HireRequests, HireQuotes, Reviews, PromoCodes, PromoRedemptions, SupportTickets, Settings (copy of the payment switches); Hangfire job tables in schema `hangfire` |
| PaymentDb | `payment` | Payment | BookingCharges (copy of each booking: amounts, commission, paid-by payment), Payments, PaymentNotifications, Refunds, CommissionRates, OwnerLedger, Payouts, PaymentSettings; Hangfire job tables in schema `hangfire` |
| TrackingDb | `tracking` | Tracking | TripTracking, LocationPoints |
| NotifyDb | `notify` | Notification | Templates, Messages, DeviceTokens, Campaigns |
| ReportDb | `report` | Reporting | BookingFacts, DailySales |

Every database also has `messaging.InboxState`, `messaging.OutboxState` and `messaging.OutboxMessage` (MassTransit
transactional outbox/inbox) and `migrations.__EFMigrationsHistory`.

## How the services' data fits together

```mermaid
flowchart LR
    subgraph IdentityDb
        U[Users]
    end
    subgraph FleetDb
        O[Owners] --> V[Vehicles]
        O --> D[Drivers]
    end
    subgraph TripDb
        R[Routes] --> S[Schedules] --> T[Trips]
    end
    subgraph BookingDb
        I[TripInventory] --> B[Bookings]
    end
    subgraph PaymentDb
        P[Payments] --> L[OwnerLedger] --> PO[Payouts]
    end
    subgraph TrackingDb
        TT[TripTracking]
    end
    subgraph NotifyDb
        M[Messages]
    end
    subgraph ReportDb
        F[BookingFacts] --> DS[DailySales]
    end
    O -. OwnerApproved .-> U
    T -. TripCreated .-> I
    B -. BookingCreated .-> P
    P -. PaymentSucceeded .-> B
    T -. TripCreated .-> TT
    B -. BookingConfirmed .-> M
    B -. BookingConfirmed .-> F
```

Dotted arrows are integration events; there are no foreign keys between databases. A column such as
`Bookings.CustomerId` or `Trips.OwnerId` holds the other service's id and is checked when the event or request
arrives, not by SQL Server.

## Conventions

| Topic | Rule |
|---|---|
| Keys | `uniqueidentifier`, created in .NET (sequential on insert by EF Core). High-volume logs (`LocationPoints`) use `bigint identity`. |
| Text | User-facing text is `nvarchar`, so Tamil and Sinhala are stored correctly; codes, phone numbers and references are `varchar`. Every database is also created with the UTF-8 collation `Latin1_General_100_CI_AS_SC_UTF8` (Aspire and the SQL scripts). |
| Names in three languages | Columns `NameEn`, `NameTa`, `NameSi` (stops, pickup points). Message templates have one row per language. |
| Money | `decimal(12,2)`, always with a `Currency` `char(3)` column (`LKR`). Report totals use `decimal(14,2)`. |
| Time | All `datetime2` values are UTC. `SriLankaTime` converts to Asia/Colombo for display and for "service date" columns (`date`). |
| Enums | Stored as `tinyint`; the numbers are fixed in code and never reused. |
| Audit | `CreatedAt/By`, `UpdatedAt/By` filled by the EF Core interceptor from the signed-in user. |
| Soft delete | `IsDeleted`, `DeletedAt/By`; a global query filter hides deleted rows. Unique indexes exclude deleted rows. |
| Concurrency | `RowVersion rowversion` on aggregates (Trip, Booking, Payment, TripInventory, Owner …); a lost update returns 409. |
| Isolation | Read-committed snapshot is on for every database, so reports do not block bookings. |
| Migrations history | `migrations.__EFMigrationsHistory` in each database. |

## Rules the database enforces

| Rule | How |
|---|---|
| A seat is sold once | `UX_BookedSeats_Trip_Seat_Active`: unique `(TripId, SeatNumber)` where `IsActive = 1`. Two customers paying for the same seat at the same moment: the second insert fails and that booking is rejected. Redis seat holds (Phase 4) stop this before payment. |
| One phone number per user | Unique `Users.PhoneNumber` (E.164, for example `+94771234567`). |
| Refresh tokens cannot be replayed | Only a SHA-256 hash is stored, unique. Re-using a rotated token revokes the whole family (all devices of that login). |
| OTP codes are not readable | Salted SHA-256 hash, 5 attempts, 5-minute expiry. |
| PayHere notifications are processed once | Unique `PaymentNotifications.IdempotencyKey`. |
| One payment order per booking attempt | Unique `Payments.OrderId`. |
| One payout per owner and period | Unique `(OwnerId, PeriodStart)` for payouts that are not cancelled. |
| One template per key, channel and language | Unique `(Key, Channel, Language)`. |
| A vehicle is registered once; a driver phone once per owner | Unique `Vehicles.RegistrationNumber` and `(OwnerId, PhoneNumber)` in FleetDb. |
| Commission stays sane | Check constraint `Percent BETWEEN 0 AND 50`. |
| One row of payment settings | Check constraint `Id = 1`. |

## Seed data (loaded by the migrations)

| Database | Seed |
|---|---|
| IdentityDb | 8 users: SuperAdmin, Operations, Finance, Support, a customer, a diaspora customer (UK number), an owner and a driver (see [setup.md](setup.md)) |
| FleetDb | Owner "Yarl Express" (approved), driver, bus NP ND-1234 (49 seats), van NP PH-5678 (14 seats), private van NP PJ-9012 (8 seats) |
| TripDb | 10 towns + BIA and Jaffna airports with Tamil and Sinhala names and pickup points; Jaffna ⇄ Colombo routes with 6 stops; 49-seat bus and 14-seat van layouts; 3 daily schedules; cancellation policy (24 h+ 90 %, 6–24 h 50 %, under 6 h 0 %); LKR 50 booking fee; festive +10 % rule; 4 airport transfer rates |
| BookingDb | Promo code `WELCOME10` (10 % off, up to LKR 500, once per user) |
| PaymentDb | Platform commission 10 %; PayHere and cash on, cash limit LKR 25,000 per booking |
| NotifyDb | 21 templates: `otp.login`, `booking.confirmed`, `booking.cancelled`, `trip.reminder` for SMS and push in English, Tamil and Sinhala |

The database migrator also creates **demo trips** for the next 14 days from the schedules (42 trips) and the matching
seat inventory in BookingDb, so a fresh install is searchable straight away.

## Applying the schema

| Where | How |
|---|---|
| Aspire | Automatic: the `dbmigrator` resource runs first, the services wait for it. |
| docker-compose | `docker compose --profile app up -d` runs the `dbmigrator` container once. |
| Command line | `ConnectionStrings__identitydb=… dotnet run --project src/Tools/Payani.DbMigrator` (one variable per database). |
| SSMS | Run `infra/sql/00-create-databases.sql`, then each `infra/sql/<service>/all-migrations.sql`. The scripts are idempotent. |
| Production | Review and run the SSMS scripts (or the migrator) in a release step; services never migrate on start outside Development. |

## Changing the schema

```bash
cd backend
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> \
  -p src/Services/Trip/Payani.Trip.Infrastructure -s src/Services/Trip/Payani.Trip.Infrastructure -o Persistence/Migrations
../infra/sql/generate-scripts.sh                                   # refresh the SSMS scripts
dotnet run --project src/Tools/Payani.DbMigrator -- --write-er-docs  # refresh docs/database-er.md
```
