using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Payani.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Base for the factories that "dotnet ef" uses to create a service's DbContext when adding migrations or
/// generating SQL scripts. No database connection is opened for those commands.
/// Override the connection with ConnectionStrings__{connection name} to run "dotnet ef database update".
/// </summary>
public abstract class PayaniDesignTimeDbContextFactory<TContext> : IDesignTimeDbContextFactory<TContext>
    where TContext : DbContext
{
    /// <summary>Aspire resource / connection string name, for example "fleetdb".</summary>
    protected abstract string ConnectionName { get; }

    /// <summary>Database name, for example "FleetDb".</summary>
    protected abstract string DatabaseName { get; }

    public TContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable($"ConnectionStrings__{ConnectionName}")
            ?? $"Server=localhost,1433;Database={DatabaseName};User Id=sa;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<TContext>()
            .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "migrations"))
            .Options;
        return Create(options);
    }

    protected abstract TContext Create(DbContextOptions<TContext> options);
}
