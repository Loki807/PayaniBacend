using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Booking.Infrastructure.Persistence;
using Payani.DbMigrator;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Identity.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Payment.Infrastructure.Persistence;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.Tracking.Infrastructure.Persistence;
using Payani.Trip.Infrastructure.Persistence;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Persistence.IntegrationTests.DatabaseFixture))]

namespace Payani.Persistence.IntegrationTests;

/// <summary>
/// One SQL Server 2022 container (needs Docker) with all eight Payani databases, created by
/// infra/sql/00-create-databases.sql and migrated with the EF Core migrations, as in a real install.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public static readonly (string Database, Type Context)[] Databases =
    [
        ("IdentityDb", typeof(IdentityDbContext)),
        ("FleetDb", typeof(FleetDbContext)),
        ("TripDb", typeof(TripDbContext)),
        ("BookingDb", typeof(BookingDbContext)),
        ("PaymentDb", typeof(PaymentDbContext)),
        ("TrackingDb", typeof(TrackingDbContext)),
        ("NotifyDb", typeof(NotificationDbContext)),
        ("ReportDb", typeof(ReportingDbContext)),
    ];

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        await CreateDatabasesAsync();
        foreach (var (database, contextType) in Databases)
        {
            await using var context = Create(contextType, database);
            await context.Database.MigrateAsync();
        }
    }

    public async ValueTask DisposeAsync() => await _sqlServer.DisposeAsync();

    public string ConnectionString(string database) =>
        new SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = database }.ConnectionString;

    public T Create<T>(string database)
        where T : DbContext => (T)Create(typeof(T), database);

    public DbContext Create(Type contextType, string database)
    {
        var builderType = typeof(DbContextOptionsBuilder<>).MakeGenericType(contextType);
        var builder = (DbContextOptionsBuilder)Activator.CreateInstance(builderType)!;
        builder.UseSqlServer(ConnectionString(database), sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "migrations"))
            .AddInterceptors(new AuditingInterceptor(TimeProvider.System, new SystemUser()));
        return (DbContext)Activator.CreateInstance(contextType, builder.Options)!;
    }

    /// <summary>Runs the same script an operator runs in SSMS, split on GO.</summary>
    private async Task CreateDatabasesAsync()
    {
        var script = await File.ReadAllTextAsync(Path.Combine(RepositoryRoot(), "infra", "sql", "00-create-databases.sql"));
        await using var connection = new SqlConnection(_sqlServer.GetConnectionString());
        await connection.OpenAsync();
        foreach (var batch in System.Text.RegularExpressions.Regex.Split(script, @"^\s*GO\s*$", System.Text.RegularExpressions.RegexOptions.Multiline | System.Text.RegularExpressions.RegexOptions.IgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            // CREATE DATABASE on a freshly started container can take longer than the 30-second default
            // on a busy CI runner, which failed every test in this project on main (2026-12-14).
            await using var command = new SqlCommand(batch, connection) { CommandTimeout = 300 };
            await command.ExecuteNonQueryAsync();
        }
    }

    public static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "backend", "Payani.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }
}
