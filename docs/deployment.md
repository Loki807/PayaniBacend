# Deployment guide: one VPS with Docker Compose

Payani runs on a single Linux server with Docker Compose. Caddy sits in front and gets HTTPS certificates from
Let's Encrypt automatically. Everything else (SQL Server, RabbitMQ, Redis, Seq, the eight services, the gateway,
the website and the admin panel) runs in containers on private Docker networks. Uploaded owner, vehicle and
driver documents are stored on a Docker volume and backed up every night together with the databases.

```
                 internet (80, 443)
                        │
                     Caddy  ── payani.lk ─────────► web (Angular SSR, Node, port 4000)
                        │   ── admin.payani.lk ───► admin (static files)
                        │   ── api.payani.lk ─────► gateway (YARP, port 8080)
                        │                              │
                        │              identity · fleet · trip · booking · payment
                        │              tracking · notification · reporting
                        │                              │
                        │              SQL Server · RabbitMQ · Redis · Seq
```

The files are in `infra/deploy/` of PayaniBacend:

| File | What it is |
|---|---|
| `docker-compose.prod.yml` | The whole production stack |
| `Caddyfile` | HTTPS, the three domains and security headers |
| `.env.example` | Every setting and secret; copy to `.env` |
| `prepare-production.sh` | One-time step: your phone becomes the Super Admin, demo users and demo schedules are switched off |
| `backup.sh` / `restore.sh` | Nightly database and document backups, and restoring one |

The website and admin images are built from the PayaniWebAdmin repository (`docker/web.Dockerfile`,
`docker/admin.Dockerfile`), so both repositories are cloned side by side on the server.

## 1. The server

| | Minimum | Recommended |
|---|---|---|
| CPU | 4 vCPU | 4 to 8 vCPU |
| Memory | 8 GB | 16 GB (SQL Server alone takes 2 GB or more) |
| Disk | 80 GB SSD | 160 GB SSD, plus off-server backup storage |
| OS | Ubuntu 24.04 LTS (x86-64) | same |

SQL Server's Linux image is x86-64 only, so pick an Intel or AMD server, not ARM. A data centre in Singapore or
Mumbai keeps latency from Sri Lanka low.

### Install Docker and harden the server

Run as root on a fresh Ubuntu server:

```bash
apt update && apt upgrade -y
apt install -y ca-certificates curl git ufw unattended-upgrades
curl -fsSL https://get.docker.com | sh        # Docker Engine and the compose plugin
docker compose version                          # 2.24 or later

# Firewall: SSH, HTTP and HTTPS only
ufw allow OpenSSH
ufw allow 80/tcp
ufw allow 443/tcp
ufw allow 443/udp
ufw enable

# Optional but wise: sign in with SSH keys only (set PasswordAuthentication no in /etc/ssh/sshd_config)
```

Docker publishes container ports past ufw, which is why the compose file binds only Caddy's 80 and 443 to the
internet; RabbitMQ (15672) and Seq (5341) are bound to `127.0.0.1` and reached through an SSH tunnel.

## 2. DNS

Create these records at your domain registrar, pointing at the server's public IP address:

| Name | Type | Value |
|---|---|---|
| `payani.lk` | A (and AAAA for IPv6) | server IP |
| `www.payani.lk` | A / AAAA | server IP (redirects to `payani.lk`) |
| `api.payani.lk` | A / AAAA | server IP |
| `admin.payani.lk` | A / AAAA | server IP |

Use your own domain if it is not `payani.lk`; the names come from `.env`. Wait until `dig +short api.payani.lk`
shows the server IP before the first start, or Let's Encrypt cannot issue the certificates.

## 3. Get the code and fill in the settings

```bash
mkdir -p /srv/payani && cd /srv/payani
git clone https://github.com/Loki807/PayaniBacend.git
git clone https://github.com/Loki807/PayaniWebAdmin.git
cd PayaniBacend/infra/deploy
cp .env.example .env
chmod 600 .env
nano .env
```

Every value is explained in `.env.example`. Generate each password and key with
`openssl rand -base64 48 | tr -d '/+=' | cut -c1-40` (SQL Server passwords also need a symbol, for example add
`#9` to the end). What you need from outside before the first start:

| Setting | Where it comes from |
|---|---|
| `PAYHERE_*` | PayHere merchant portal: the merchant id, the merchant secret for your domain (Settings > Domains & Credentials, add `api.payani.lk` and `payani.lk`), and an API key with Payment Retrieval and Refund (Settings > API Keys). Start with `PAYHERE_MODE=Sandbox` and a sandbox account; switch to `Live` when PayHere approves you |
| `TEXTLK_API_KEY`, `TEXTLK_SENDER_ID` | https://app.text.lk > Developers; the sender id must be approved by Text.lk |
| `SMTP_*`, `EMAIL_FROM` | Your mail provider (for example Google Workspace, Zoho, Amazon SES or Brevo) |
| `EXPO_ACCESS_TOKEN` | Only if "enhanced push security" is on in the Expo project |
| `PRIMEUI_LICENSE_KEY` | PrimeUI (the admin panel shows a licence notice without it) |
| `ACME_EMAIL` | Any address you read; Let's Encrypt writes there about expiring certificates |

The services refuse to start in Production with development shortcuts: the PayHere simulator, log-only SMS or
e-mail, and the fixed test code 123456 are all rejected. Secrets live only in `.env` on the server; nothing
secret is in the images or in git.

## 4. First start

```bash
cd /srv/payani/PayaniBacend/infra/deploy
docker compose -f docker-compose.prod.yml build        # 10 to 20 minutes the first time
docker compose -f docker-compose.prod.yml up -d
docker compose -f docker-compose.prod.yml ps
```

What happens on `up`:

1. SQL Server starts; `sqlserver-init` creates the eight databases and one login per service (each login can only
   open its own database).
2. `dbmigrator` applies every migration and exits (`Exited (0)` in `ps` is correct). It runs on every `up`, so new
   migrations are applied automatically on each release.
3. The services, the gateway, the website and the admin panel start; Caddy requests the certificates (watch with
   `docker compose -f docker-compose.prod.yml logs -f caddy`).

Then make your phone number the Super Admin and switch off the demo data that development uses:

```bash
./prepare-production.sh +9477XXXXXXX
```

This keeps the route catalogue, stops, seat layouts, price and cancellation rules and message templates, and:
moves the seeded Super Admin account to your number, blocks the other seven demo users, and switches off the
demo operator "Yarl Express" and its three schedules (no demo trips are generated; production never creates
demo trips). Run it again any time to move the Super Admin to another number. The seeded promo code `WELCOME10`
stays active; switch it off on the admin panel's Promo codes page if you do not want it.

Check that it works:

```bash
curl -s https://api.payani.lk/health/live     # Healthy
curl -sI https://payani.lk | head -1          # HTTP/2 200
```

Open https://admin.payani.lk, sign in with your phone (the code arrives by SMS), and add your team on the Users
page (Operations, Finance, Support).

## 5. Mobile apps

Both Expo apps read the gateway address from `EXPO_PUBLIC_API_URL`, set per EAS environment (run in
`apps/customer` and again in `apps/driver` of PayaniCustomerApp):

```bash
eas env:create --environment production --name EXPO_PUBLIC_API_URL --value https://api.payani.lk --visibility plaintext
eas build --profile production --platform all
```

The customer app's Android maps key (`GOOGLE_MAPS_ANDROID_API_KEY`) is set the same way; PayaniCustomerApp's
README has the details. Store submission (Google Play and the App Store) is a separate step with `eas submit`.

## 6. Updating to a new version

```bash
cd /srv/payani/PayaniBacend && git pull
cd /srv/payani/PayaniWebAdmin && git pull
cd /srv/payani/PayaniBacend/infra/deploy
./backup.sh                                                   # always back up before a release
sed -i 's/^PAYANI_VERSION=.*/PAYANI_VERSION=2026-12-20/' .env  # a new tag keeps the old images for rollback
docker compose -f docker-compose.prod.yml build
docker compose -f docker-compose.prod.yml up -d               # migrator runs, then the services restart
docker image prune -f
```

Rolling back: set `PAYANI_VERSION` back to the previous tag and run `up -d` again. Database migrations are not
undone by a rollback; if a release changed the database in a way the old version cannot use, restore the backup
taken before the release (section 8).

## 7. Backups

`backup.sh` writes a full backup of each database (`.bak.gz`) and a `documents.tar.gz` of the uploaded documents
to `/var/backups/payani/<date>/`, and deletes folders older than `BACKUP_KEEP_DAYS` (14). Schedule it as root:

```bash
crontab -e
# every night at 02:15 server time
15 2 * * * /srv/payani/PayaniBacend/infra/deploy/backup.sh >> /var/log/payani-backup.log 2>&1
```

A backup on the same server does not survive losing the server. Copy the folder off the server every night as
well, for example with rclone to any S3-compatible storage (Backblaze B2, Wasabi, Cloudflare R2, AWS S3):

```bash
apt install -y rclone && rclone config                 # create a remote named "offsite"
# in the same crontab, after the backup:
45 2 * * * rclone sync /var/backups/payani offsite:payani-backups --exclude 'sql/**'
```

Also turn on your VPS provider's weekly server snapshots if it offers them.

## 8. Restoring a backup

```bash
cd /srv/payani/PayaniBacend/infra/deploy
./restore.sh /var/backups/payani/2026-12-10T0215Z
```

It stops the services, restores all eight databases and the documents, re-links the service logins and starts
everything again. Try a restore on a spare server once, so you know it works before you need it.

## 9. Day-to-day operations

| Task | Command (in `infra/deploy`) |
|---|---|
| Status | `docker compose -f docker-compose.prod.yml ps` |
| Logs of one service | `docker compose -f docker-compose.prod.yml logs -f --tail 200 booking-api` |
| Restart one service | `docker compose -f docker-compose.prod.yml restart payment-api` |
| Disk use | `docker system df` and `du -sh /var/backups/payani` |
| SQL Server shell | `docker compose -f docker-compose.prod.yml exec sqlserver /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -P "$(grep ^MSSQL_SA_PASSWORD .env \| cut -d= -f2-)"` |

**Seq (logs of every service)** and the **RabbitMQ management page** listen only on the server itself. Open them
through an SSH tunnel from your computer:

```bash
ssh -L 5341:127.0.0.1:5341 -L 15672:127.0.0.1:15672 root@<server ip>
# then browse http://localhost:5341 (user admin, SEQ_ADMIN_PASSWORD) and http://localhost:15672 (RABBITMQ_USER)
```

In Seq, filter by `Application = 'payani-booking'` or by a request's `CorrelationId` to follow one booking through
every service. Set up a Seq alert (for example on `@Level = 'Error'`) to receive an e-mail when errors appear.

**Scheduled jobs** run inside the services (Hangfire, Sri Lanka time): trip generation at 01:30, seat-hold expiry
every minute, refunds every minute, campaigns and trip reminders every few minutes, message retries every
10 minutes, and the nightly report rebuild at 02:15. Their dashboards are not exposed in production; failures
appear in Seq. Owner payouts are not automatic: each Monday Finance generates last week's payouts on the admin
panel's Payouts page, pays them by bank transfer and records the bank reference.

**Certificates** renew automatically. If a domain shows a certificate error, check
`docker compose -f docker-compose.prod.yml logs caddy` (usually DNS not pointing at the server, or port 80 blocked).

## 10. Security checklist

- `.env` is `chmod 600` and is never committed; rotate a secret by changing it in `.env` and running `up -d`
  (changing `JWT_SIGNING_KEY` signs everyone out)
- Only ports 22, 80 and 443 are open; SSH uses keys
- `prepare-production.sh` has been run (no demo users can sign in, no demo trips)
- PayHere: the domains are registered for your merchant secret, and the notify URL
  `https://api.payani.lk/api/payment/webhooks/payhere` is reachable
- Backups run nightly, are copied off the server, and a restore has been tried once
- OS updates: `unattended-upgrades` is on; reboot monthly (`docker compose ... up -d` is not needed after a
  reboot: every container restarts by itself)
- SQL Server Express is free but limited to 10 GB per database and about 1.4 GB of memory for its buffer pool;
  set `MSSQL_PID` to `Standard` (with a licence) when the platform outgrows it
