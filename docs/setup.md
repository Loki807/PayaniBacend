# Setup and run guide

This guide is for development. To run Payani on a server, see [deployment.md](deployment.md).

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
demo trips, and exits ("Finished" in the dashboard). Identity (http://localhost:5101), Fleet (http://localhost:5102),
Trip (http://localhost:5103), Booking (http://localhost:5104) and Payment (http://localhost:5105) start after it,
and the gateway (http://localhost:5100) after them.

### PayHere: simulator or sandbox

In Development Payment Service uses the **PayHere simulator**: checkout opens a local page
(http://localhost:5100/api/payment/simulator/checkout) with *Pay now*, *Cancel* and *Card declined*, and it sends a
properly signed notification through the real webhook code. No PayHere account or secret is needed.

To use the real **PayHere sandbox** instead:

1. Sign up at https://sandbox.payhere.lk. Under *Settings → Domains & Credentials* add your domain (for local
   testing your tunnel host, for example `abcd.ngrok-free.app`) and copy the **Merchant ID** and **Merchant Secret**.
2. Under *Settings → API Keys* create a Business App with the *Refund* permission and copy the **App ID** and
   **App Secret** (needed for refunds).
3. Make the webhook reachable from the internet, for example `ngrok http 5100`.
4. Store the values as user-secrets of the Payment API (never in appsettings or code):

```bash
cd backend
p=src/Services/Payment/Payani.Payment.Api
dotnet user-secrets set "PayHere:Mode" "Sandbox" --project $p
dotnet user-secrets set "PayHere:MerchantId" "<merchant id>" --project $p
dotnet user-secrets set "PayHere:MerchantSecret" "<merchant secret>" --project $p
dotnet user-secrets set "PayHere:AppId" "<app id>" --project $p
dotnet user-secrets set "PayHere:AppSecret" "<app secret>" --project $p
dotnet user-secrets set "PayHere:NotifyUrl" "https://<your-ngrok-host>/api/payment/webhooks/payhere" --project $p
```

With docker-compose put the same values in `infra/.env` (`PAYHERE_MODE`, `PAYHERE_MERCHANT_ID`, …). Pay with the
test card numbers from PayHere's sandbox documentation; no real money moves.

### Notifications: SMS (Text.lk), push (Expo) and e-mail (SMTP)

Notification Service (port 5107) sends the login code, booking confirmation and cancellation by SMS, push and
e-mail, plus the "trip started", "new hire quote" and trip reminder (2 hours before departure) messages, in the
customer's language. In Development SMS and e-mail go to the log (Seq: `DEV SMS`, `DEV EMAIL`) and pushes go to the
Expo push service. The message log is at `GET /api/notification/admin/messages` (admins).

To send real SMS, create an API token in the Text.lk dashboard (Developers, API) and use your approved sender id:

```bash
cd backend/src/Services/Notification/Payani.Notification.Api
dotnet user-secrets set "Sms:Provider" "TextLk"
dotnet user-secrets set "Sms:TextLk:ApiKey" "<your Text.lk API token>"
dotnet user-secrets set "Sms:TextLk:SenderId" "<approved sender id, up to 11 characters>"
```

E-mail over SMTP (any provider, for example Gmail with an app password, Amazon SES or Brevo):

```bash
dotnet user-secrets set "Email:Provider" "Smtp"
dotnet user-secrets set "Email:Host" "smtp.example.com"
dotnet user-secrets set "Email:Port" "587"
dotnet user-secrets set "Email:UserName" "<smtp user>"
dotnet user-secrets set "Email:Password" "<smtp password>"
dotnet user-secrets set "Email:FromAddress" "no-reply@your-domain.lk"
```

Then send yourself a test as an admin: `POST /api/notification/admin/test` with
`{"channel":1,"recipient":"07XXXXXXXX","text":"Payani test"}` (channel 1 = SMS, 3 = e-mail). The answer shows what
Text.lk or the SMTP server replied. Pushes need a development build of the apps (Expo Go cannot receive them on
Android) and, for Android, FCM credentials uploaded to the Expo project (`eas credentials`). With docker-compose, set
`SMS_PROVIDER`, `TEXTLK_*`, `EMAIL_PROVIDER` and `SMTP_*` in `infra/.env` instead.

### Admin panel

In a second terminal, from the PayaniWebAdmin repo:

```bash
npm ci
npm start                    # http://localhost:4300, talks to the gateway on 5100
```

Sign in with **+94770000001** (SuperAdmin) and code **123456**. The other admin numbers below show what each role
can do. Set `PRIMEUI_LICENSE_KEY` to hide PrimeNG's licence notice (see that repo's README).

### Customer website

In another terminal, from the PayaniWebAdmin repo (after `npm ci`):

```bash
npm run start:web            # http://localhost:4200, server-side rendered, talks to the gateway on 5100
```

PayHere sends the browser back to `http://localhost:4200/booking/<id>/done` (the Development `PayHere:ReturnUrl`),
so keep the website on port 4200 when you test card payments. Sign in with the demo customer **0770000010** and
code **123456**. A production build runs with `npm run build:web` and
`PORT=4000 API_INTERNAL_URL=http://localhost:5100 SITE_URL=https://payani.lk npm run serve:ssr:payani-web`.
For a public site, add its address to the gateway's `Cors:AllowedOrigins` and set `PayHere:ReturnUrl`,
`PayHere:CancelUrl` and `Notifications:WebBaseUrl` to it.

## 3. Run with docker-compose (alternative)

```bash
cd infra
cp .env.example .env        # edit the passwords and the JWT key
docker compose up -d        # SQL Server, RabbitMQ, Redis, Seq; sqlserver-init creates the 8 databases
docker compose ps
```

Then either run everything in containers:

```bash
docker compose --profile app up -d --build   # dbmigrator (runs once), identity :5101, fleet :5102, trip :5103, booking :5104, payment :5105, gateway :5100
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

# Fleet, Trip, Booking and Payment: the same four settings, with their own database
for svc in Fleet:fleetdb Trip:tripdb Booking:bookingdb Payment:paymentdb; do
  p=src/Services/${svc%%:*}/Payani.${svc%%:*}.Api
  dotnet user-secrets set "Jwt:SigningKey" "<JWT_SIGNING_KEY from infra/.env>" --project $p
  dotnet user-secrets set "ConnectionStrings:${svc##*:}" "$(printenv ConnectionStrings__${svc##*:})" --project $p
  dotnet user-secrets set "ConnectionStrings:rabbitmq" "amqp://payani:<RABBITMQ_PASSWORD>@localhost:5672" --project $p
  dotnet user-secrets set "ConnectionStrings:redis" "localhost:6379" --project $p
done
dotnet run --project src/Services/Fleet/Payani.Fleet.Api            # http://localhost:5102/swagger
dotnet run --project src/Services/Trip/Payani.Trip.Api              # http://localhost:5103/swagger, /hangfire
dotnet run --project src/Services/Booking/Payani.Booking.Api        # http://localhost:5104/swagger, /hangfire (finds Trip on :5103)
dotnet run --project src/Services/Payment/Payani.Payment.Api        # http://localhost:5105/swagger, /hangfire (PayHere simulator)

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
Development Notification Service writes the SMS to its log instead of sending it (Seq: search `DEV SMS`). Set up
Text.lk as below to send real SMS.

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
http://localhost:5102/swagger, Trip http://localhost:5103/swagger, Booking http://localhost:5104/swagger, Payment
http://localhost:5105/swagger, Tracking http://localhost:5106/swagger, Notification http://localhost:5107/swagger.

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

### Customer app (Phase 5)

The customer app is in the PayaniCustomerApp repo; its README has the details.

```bash
pnpm install
pnpm start                   # Expo Go: scan the QR code; emulators reach the gateway on this computer's port 5100
```

A phone on the same Wi-Fi needs the gateway on the network: start Aspire with
`Payani__GatewayOnLan=true dotnet run --project src/Payani.AppHost` (or run the gateway with
`ASPNETCORE_URLS=http://0.0.0.0:5100`) and allow port 5100 through the firewall. Sign in with **0770000010** and
code **123456**; card payments open the PayHere simulator.

### Book a seat and pay (Phase 4)

```bash
# as the demo customer (0770000010), TOKEN from "Sign in with a test user"; TRIP = a trip id from the search above
TRIP=$(curl -s "$G/api/trip/search?fromStopId=$JAF&toStopId=$CMB&date=$(date -d tomorrow +%F)" | jq -r '.[0].tripId')
curl -s "$G/api/booking/trips/$TRIP/seats" | jq '{availableSeats, first: .seats[0:4]}'
HOLD=$(curl -s -X POST $G/api/booking/holds -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d "{\"tripId\":\"$TRIP\",\"seatNumbers\":[\"5\",\"6\"]}" | tee /dev/stderr | jq -r .holdId)
BOOKING=$(curl -s -X POST $G/api/booking/bookings -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' -d "{
  \"holdId\":\"$HOLD\", \"paymentMethod\":1, \"promoCode\":\"WELCOME10\",
  \"contact\":{\"name\":\"Kumar Raj\",\"phone\":\"0771112223\",\"email\":\"kumar@example.com\",\"isForSomeoneElse\":false},
  \"passengers\":[{\"fullName\":\"Kumar Raj\",\"phoneNumber\":\"0771112223\",\"gender\":2},
                  {\"fullName\":\"Malar Raj\",\"phoneNumber\":\"0771112224\",\"gender\":1}]}" | jq -r .id)
# start PayHere checkout: the app posts .fields as a form to .actionUrl
curl -s -X POST $G/api/payment/checkout -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d "{\"bookingId\":\"$BOOKING\"}" | tee /tmp/checkout.json | jq '{actionUrl, orderId, amount}'
# the simulator's "Pay now" button, without a browser:
curl -s -o /dev/null -w '%{http_code} %{redirect_url}\n' -X POST $G/api/payment/simulator/complete \
  -d "order_id=$(jq -r .orderId /tmp/checkout.json)&outcome=paid"
sleep 3; curl -s $G/api/booking/bookings/$BOOKING -H "Authorization: Bearer $TOKEN" | jq '{status, paymentState, tickets: [.passengers[].ticket.code]}'
# what cancelling would refund, then cancel
curl -s $G/api/booking/bookings/$BOOKING/cancellation-quote -H "Authorization: Bearer $TOKEN" | jq
curl -s -X POST $G/api/booking/bookings/$BOOKING/cancel -H "Authorization: Bearer $TOKEN" -H 'Content-Type: application/json' \
  -d '{"reason":"Plans changed"}' | jq '{status, refundAmount}'
```

`paymentMethod` is 1 for PayHere and 2 for cash to the driver (confirmed at once). Status 1 is Pending, 2
Confirmed, 3 Cancelled, 4 Expired. In the browser, open the simulator by posting the checkout fields, or use the
admin panel's Bookings and Payments pages to follow the booking. Refunds are sent by a job every minute.

| Admin role | In the admin panel |
|---|---|
| SuperAdmin | everything, including admin roles, the audit log and report recalculation |
| Operations | approvals, stops, routes, layouts, schedules, trips, blocking users, cancelling bookings, promo codes, push and SMS campaigns |
| Finance | price rules, booking fees, refund policies, payment settings, commission, refund retries, cash collected, sales reports and CSV, weekly owner payouts |
| Support | reads approvals, network, trips and users |

| UI | URL | Login |
|---|---|---|
| Aspire dashboard | http://localhost:15100 | token link in the console |
| Seq logs | http://localhost:5341 | none (local only) |
| RabbitMQ | http://localhost:15672 | `payani` / your RabbitMQ password |
| SSMS | `localhost,1433` | `sa` / your SQL password, tick *Trust server certificate* |
| Admin panel | http://localhost:4300 | +94770000001, code 123456 |
| Hangfire (trip jobs) | http://localhost:5103/hangfire | Development only |
| Hangfire (booking expiry, refunds) | http://localhost:5104/hangfire, http://localhost:5105/hangfire | Development only |

The database design, ER diagrams and SSMS scripts are described in [database.md](database.md).

## 5. Tests

```bash
cd backend
dotnet build Payani.slnx
dotnet test --project tests/Payani.BuildingBlocks.Tests             # 42 unit tests
dotnet test --project tests/Payani.ApiGateway.Tests                 # 19 gateway tests (no Docker needed)
dotnet test --project tests/Payani.Services.Domain.Tests            # 80 domain tests for every service
dotnet test --project tests/Payani.BuildingBlocks.IntegrationTests  # 6 tests, Docker (SQL Server + RabbitMQ)
dotnet test --project tests/Payani.Persistence.IntegrationTests     # 23 tests, Docker: all 8 databases, seed, constraints
dotnet test --project tests/Payani.Identity.IntegrationTests        # 13 tests, Docker: the Identity API end to end
dotnet test --project tests/Payani.Fleet.IntegrationTests           # 5 tests, Docker: onboarding and approvals
dotnet test --project tests/Payani.Trip.IntegrationTests            # 21 tests, Docker: search, owner trips and schedules, admin
dotnet test --project tests/Payani.Booking.IntegrationTests         # 26 tests, Docker (SQL Server + Redis): holds, saga, expiry, promo codes
dotnet test --project tests/Payani.Payment.IntegrationTests         # 19 tests, Docker: PayHere, webhook, refunds, ledger, payouts
dotnet test --project tests/Payani.Tracking.IntegrationTests        # 4 tests, Docker: positions and the live hub
dotnet test --project tests/Payani.Notification.IntegrationTests    # 21 tests, Docker: templates, events, retries, campaigns
dotnet test --project tests/Payani.Reporting.IntegrationTests       # 3 tests, Docker: sales facts, duplicates, CSV export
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
| `PayHere Sandbox/Live mode needs PayHere:MerchantId…` on start | Set the PayHere user-secrets above, or remove `PayHere:Mode` to use the simulator in Development |
| Booking says `trip.unavailable` | Trip Service is not running on :5103 (or `services:trip-api` points elsewhere) |
| Integration tests fail with Docker errors | Start Docker; on first run the SQL Server image (about 1.5 GB) is downloaded |
| `otp.throttled` when asking for a code | Wait 60 seconds between codes for the same number (5 per hour). The gateway also allows 10 OTP calls per 5 minutes per IP |
| Admin panel shows "Invalid PrimeUI License" | Set `PRIMEUI_LICENSE_KEY` before `npm start` (PayaniWebAdmin README) |
| No trips in search | Trips are made 30 days ahead at 01:30; make them now in the admin panel (Trips → Make trips) |
| Identity does not start under Aspire | Open the `dbmigrator` logs in the dashboard: Identity waits until the migrator finishes without errors |
| `Login failed for user 'sa'` after changing the Aspire SQL password | The data volume keeps the old password: `docker volume rm payani-sqlserver-data` (deletes the data) |
