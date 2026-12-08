# SQL scripts for SSMS

| Script | What it does | When to run |
|---|---|---|
| `00-create-databases.sql` | Creates the 8 service databases (UTF-8 collation for Tamil and Sinhala, read-committed snapshot) | Once per SQL Server instance. docker-compose runs it for you. Aspire creates the databases itself. |
| `01-create-app-logins.sql` | One login per service, each limited to its own database | Staging and production. Needs SQLCMD mode in SSMS. |

| `<service>/all-migrations.sql` | Every table, index and seed row of that service's database (identity, fleet, trip, booking, payment, tracking, notification, reporting). Idempotent: steps already applied are skipped | After `00-create-databases.sql`, in any order. Run again after pulling new migrations. |
| `generate-scripts.sh` | Regenerates the `all-migrations.sql` files from the EF Core migrations | After adding a migration. CI fails if the scripts are out of date. |

In SSMS open a script and press F5 (each script switches to its database). With sqlcmd:

```bash
sqlcmd -S localhost,1433 -U sa -C -i infra/sql/00-create-databases.sql
for s in identity fleet trip booking payment tracking notification reporting; do
  sqlcmd -S localhost,1433 -U sa -C -b -i infra/sql/$s/all-migrations.sql
done
```

The table design is explained in [docs/database.md](../../docs/database.md).

## Connecting with SSMS

- Server name: `localhost,1433`
- Authentication: SQL Server Authentication, login `sa`, the password from `infra/.env` (docker-compose) or from the Aspire dashboard's `sqlserver-password` parameter
- Options > Connection Properties: tick **Trust server certificate** (the dev container uses a self-signed certificate)
