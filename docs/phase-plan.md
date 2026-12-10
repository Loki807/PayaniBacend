# Phase plan

Every phase follows the same cycle: plan → build on a branch → unit and integration tests → CI green →
pull request with run instructions → review and OK from the product owner → merge → next phase.

| Phase | Scope | Repo(s) | Status |
|---|---|---|---|
| 1 | Solution setup: folders, Aspire AppHost, docker-compose (SQL Server, RabbitMQ, Redis, Seq), YARP gateway, BuildingBlocks, CI | PayaniBacend | Done |
| 2 | Identity Service (phone OTP, JWT + rotating refresh tokens, roles) and the database design for every service: ER diagrams, EF entities, migrations, SSMS scripts, seed data | PayaniBacend | Done |
| 3 | Fleet + Trip Services; admin panel (approvals, routes, stops, trips) | PayaniBacend, PayaniWebAdmin | Done |
| 4 | Booking + Payment Services: saga, Redis seat holds, PayHere sandbox, refunds; admin bookings and payments pages | PayaniBacend, PayaniWebAdmin | Done |
| 5 | Customer Expo app for bus and shared van: search, seat map, booking, payment, QR tickets, cancel, reviews | PayaniCustomerApp, PayaniBacend | Done |
| 6 | Driver Expo app (`apps/driver` in the PayaniCustomerApp monorepo): trips, passenger list, QR scan, no-show, start and end trip, background GPS, hire quotes; Tracking Service and live tracking in the customer app; private van hire and airport transfer booking (request, owner quote, accept) | PayaniCustomerApp, PayaniBacend | Done |
| 7 | Notification Service (SMS via Text.lk, push via Expo, email via SMTP), push in both apps, the Angular SSR customer website and the admin Notifications page | PayaniBacend, PayaniWebAdmin, PayaniCustomerApp | Done |
| 8 | Reporting Service and sales dashboard, weekly owner payouts, promo codes, push and SMS campaigns from the admin panel; owner sign-up with documents, fleet, schedule editing and earnings in the driver app; more tests; Dockerfiles and a deployment guide for one VPS with Docker Compose and automatic HTTPS | all | In review |

## What Phase 8 delivers

- **Reporting Service** (`/api/reporting`, port 5108, ReportDb)
  - Builds daily sales facts from booking, payment and refund events (idempotent per event); a nightly rebuild at
    02:15 Sri Lanka time, and a Recalculate button for the Super Admin
  - Sales overview for any date range: bookings, seats, gross sales, refunds, net sales, Payani commission, cash
    collected, compared with the previous period; per day, per trip type, top routes and top operators; CSV export
- **Weekly owner payouts** (Payment Service)
  - The week runs Monday to Sunday, Sri Lanka time. Finance generates the payouts for a finished week: each owner's
    unpaid ledger entries (fares minus commission, refunds and cash the owner already collected) go into one payout
  - Approve, mark paid with the bank reference (the owner gets an SMS), mark failed, or cancel (the entries go back
    to the open balance); bank sheet CSV for the week
  - Owners see their share, open balance and payouts in the driver app
- **Promo codes** (Booking Service and admin): create, edit, switch on and off, limits per code and per customer,
  route and trip-type limits, redemptions list
- **Campaigns** (Notification Service and admin): push or SMS in Tamil, English and Sinhala to all customers,
  customers of a route, all owners or all drivers; audience count before sending; send now or schedule; length limits per
  SMS part and push field; delivery counts
- **Admin panel**: the dashboard shows the sales overview; new Payouts, Promo codes and Campaigns pages
- **Driver app (owners)**: anyone can sign in and apply as an owner (person or company, NIC, bank account); upload
  documents with the camera or a file; add vehicles and drivers with their documents; a progress screen until
  approval; schedules (create, edit days, times, prices, deactivate, change one upcoming trip's price); earnings
  for this week, last week or this month, and payout details
- **Deployment**: `infra/deploy/` with a production compose file, Caddy with automatic HTTPS, per-service SQL
  logins, nightly database and document backups, restore, and a one-time production preparation script;
  website and admin Dockerfiles in PayaniWebAdmin; [deployment.md](deployment.md) walks through it
- **Tests**: integration tests for reporting, payouts, promo codes and campaigns; admin page tests; driver app
  owner screens and helpers

## What Phase 7 delivers

- **Notification Service** (`/api/notification`, port 5107)
  - SMS through Text.lk, push through the Expo push service (FCM and APNs underneath), email through SMTP (MailKit); keys only in user-secrets or environment variables. In Development the senders write the message to the log instead (`DEV SMS ...`); the service refuses to start with log senders outside Development
  - Sign-in codes: Identity publishes `OtpRequested` through its outbox and Notification sends the SMS; the stored copy hides the code
  - Booking confirmed (SMS with a link to the QR tickets, `/t/<codes>` on the website, plus email when the booking has one), booking cancelled (with the refund), trip reminder 2 hours before departure (job every 5 minutes), trip started (push), new hire quote (push)
  - 33 templates (SMS, push, email × ta, en, si) that admins can reword; placeholders are checked; falls back to English when a language is missing
  - Message log with status, provider id, error and attempts; failed messages are retried for 6 hours (every 10 minutes); messages older than a year are deleted (03:45 Sri Lanka time)
  - Push devices: `POST /api/notification/devices` and `DELETE /api/notification/devices/{token}`; tokens Expo reports as gone are switched off
  - Admin: templates, message log with resend, test SMS or email (`/api/notification/admin/...`)
  - 17 integration tests (templates, every event, reminders, retries, devices, admin, Text.lk and Expo request formats)
- **Customer and driver apps**: register for push after sign-in, unregister on sign-out, Android channel, a tap opens the booking, the live trip or the hire request
- **Customer website** (`payani-web` in PayaniWebAdmin, Angular SSR, port 4200 in development, 4000 when built)
  - Search, results with filters and sorting, trip page with the seat map (or seat count for shared vans) and a 10-minute hold, checkout (passengers, pickup and drop, booking for someone else, promo code, PayHere or cash), PayHere hand-off and return pages, My bookings with QR tickets, cancel with the refund shown first, reviews, private van and airport transfer requests with quotes, account with saved passengers
  - Public ticket page for the SMS link (`/t/<code>.<code>`), route pages (`/bus/<slug>`, `/van/<slug>`), routes list, about, FAQ, contact, terms, privacy and refund policy
  - Tamil, Sinhala and English (cookie `payani_lang` or `?lang=`), rendered on the server in the visitor's language; titles, descriptions, canonical links, JSON-LD (BusTrip, FAQPage), `sitemap.xml` and `robots.txt`
  - Account pages render in the browser; public pages on the server
- **Admin panel**: Notifications page (wording, sent messages with resend, test message); the API clients moved to `projects/shared` and are used by both Angular apps
- Push and SMS campaigns from the admin panel move to Phase 8 (decided 2026-12-10). Live tracking stays in the app; the website does not show it

## What Phase 6 delivers

- **Trip Service**: driver and owner trip day (`/api/trip/fleet/trips`): today's trips (Sri Lanka date) and any trip still running; owners see all their trips, drivers their own and unassigned ones; start (from 2 hours before departure to 6 hours after arrival, assigns the driver) and end a trip, which publish `TripStarted` and `TripCompleted`; `GET /api/trip/cancellation-policy?tripType=`
- **Booking Service**
  - Passenger list per trip (`/api/booking/fleet/trips/{id}/passengers`), QR ticket scan (`payani:ticket:<code>` or the bare code), board, no-show (a no-show passenger can still board), cash collected
  - Private van hire and airport transfers: customers send a request (`/api/booking/hire-requests`); a fixed airport transfer rate becomes an instant quote; approved owners see open requests and send quotes with one of their vehicles, or withdraw them; the customer accepts a quote and pays (PayHere within 30 minutes, or cash under the cash limit); requests without an accepted quote expire one hour before pickup (job every 5 minutes)
  - Hire jobs for owners and drivers (`/api/booking/fleet/hire-jobs`) with start and end, which drive live tracking like a scheduled trip
  - Trip started / completed: the trip inventory moves to Departed then Completed and confirmed bookings are completed (so they can be reviewed)
- **Tracking Service** (`/api/tracking`, port 5106, hub `/hubs/tracking`)
  - The driver app posts GPS fixes in batches of up to 200 (`POST /api/tracking/trips/{id}/positions`) while the trip runs; the last position is kept per trip, the history for 30 days (purge job 03:30 Sri Lanka time)
  - SignalR hub with a Redis backplane: `Watch(tripId)` / `Unwatch(tripId)`, pushes `Position` and `Status`; only admins, the trip's owner or driver, and customers booked on the trip may watch
  - `GET /api/tracking/trips/{id}` (last position and status), `GET /api/tracking/admin/running`
- **Tests**: 3 Trip fleet tests, 8 fleet and hire tests in Booking, 4 Tracking tests (positions, hub access, live push)
- **Driver app** (`apps/driver` in PayaniCustomerApp): owner and driver sign-in, the day's trips and hire jobs, start and end, passenger list with board, no-show and cash received, QR ticket scan with the camera, GPS shared in the background during a trip (development build; while open in Expo Go), owners' hire requests and quotes
- **Customer app**: private van and airport transfer requests (fixed airport prices book at once), quotes that refresh while waiting, accept and pay with PayHere or cash; live map of the vehicle (react-native-maps + SignalR) from an hour before departure
- **Shared mobile packages**: `packages/core` (session, storage, errors, formatting) used by both apps; the API client gains Tracking and `watchTrip` for the hub
- Owner sign-up with documents in the app, schedule editing and earnings moved to Phase 8 with payouts (decided 2026-12-10)

## What Phase 5 delivers

- **Customer app** (PayaniCustomerApp: pnpm + Turborepo, Expo SDK 57, runs in Expo Go)
  - Phone OTP sign-in, profile, saved passengers, language (ta / en / si) saved on the phone and in the account
  - Search buses and shared vans by town and date, filters (A/C, time of day, vehicle type) and sorting (departure, price, duration), next and previous day
  - Live seat map for buses, a seat count for shared vans, a 10-minute hold with a countdown
  - Checkout: one passenger per seat (ladies-only seats checked), pickup and drop points, booking for someone else, promo code, PayHere or cash when the admin allows it
  - PayHere inside the app, then a confirmed booking with a QR e-ticket per passenger
  - My trips (upcoming, past), cancel with the refund shown first, rate and review after the trip
  - `packages/api` generated from the services' OpenAPI documents; `packages/ui`; `packages/i18n` with a check for missing strings
  - Tests on the booking flow screens and a live test of the whole flow against the backend
- **Backend additions**
  - `POST /api/booking/bookings/{id}/review`: one rating (1-5) and comment per booking, once the trip has ended; the booking shows the review and whether it can still be rated
  - `GET /api/booking/payment-options` (public): which payment methods are on and the cash limit, so the app shows only what can be used
  - AppHost switch `Payani:GatewayOnLan=true` so a phone on the same Wi-Fi can reach the gateway
- Private van hire and airport transfer booking moved to Phase 6 (decided 2026-12-09)

## What Phase 4 delivers

- **Booking Service** (`/api/booking`, port 5104)
  - Live seat map (public): free, held by someone else, or booked
  - Seat holds for 10 minutes in Redis: a Lua script takes every seat or none, so two customers can never hold the same seat; pick seat numbers, or give a count to take the next free seats
  - Bookings from a hold: one passenger per seat, ladies-only seats checked, pickup and drop points, promo codes, contact for someone else; fare, booking fee and refund policy come from Trip Service at booking time and are kept on the booking
  - Double booking is stopped three ways: the Redis hold, the unique index on active `(TripId, SeatNo)`, and `rowversion` on the trip inventory
  - Card (PayHere) bookings stay Pending until Payment Service reports the payment; cash-to-driver bookings (when allowed, under the cash limit) and fully discounted bookings are confirmed at once
  - QR e-tickets (one per passenger), My bookings, cancellation quote and cancel; refund = policy percent of the fare paid for the notice given (booking fee not refunded)
  - Hangfire job every minute expires unpaid bookings whose hold ran out (2 minutes grace) and frees the seats; a payment that arrives later is refunded in full
  - Trip cancelled by the operator or admin: every booking is cancelled with a full refund, booking fee included
  - Admin: search bookings, detail, cancel (policy or full refund), mark cash collected, today's summary
- **Payment Service** (`/api/payment`, port 5105)
  - PayHere checkout: the app posts the signed form fields to PayHere; only the server notification (`/api/payment/webhooks/payhere`, md5sig checked, stored once per order + payment id + status) confirms a payment
  - PayHere modes: `Simulator` (Development only: a local payment page with Pay, Cancel and Card declined), `Sandbox`, `Live`
  - Refunds through PayHere's Refund API, sent by a job every minute with up to 5 automatic attempts; finance can retry from the admin panel; a second payment for the same booking is refunded automatically
  - Commission rates (platform, trip type, operator, operator + trip type) and the operator ledger: fare, commission, refund, cash collected
  - Admin: payment methods on/off and cash limit (Booking Service gets them as `PaymentSettingsChanged`), commission, payments with their PayHere notifications, refunds, operator balances; operators see their own balance and ledger
- **Admin panel**: Bookings, Payments, Refunds and Payment settings pages
- **Tests**: 14 Booking API tests (holds under a race of 12 customers, saga, expiry, late payment, trip cancellation) and 11 Payment API tests (signatures, idempotent webhook, duplicate payment, simulator, ledger, refunds); 20 more domain tests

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
