using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Payani.BuildingBlocks.Infrastructure.Persistence;

public static class PersistenceExtensions
{
    /// <summary>
    /// Registers <typeparamref name="TContext"/> on SQL Server using the connection string named
    /// <paramref name="connectionName"/> (Aspire injects it as ConnectionStrings__{name}), plus auditing and a health check.
    /// </summary>
    public static IHostApplicationBuilder AddPayaniSqlServer<TContext>(this IHostApplicationBuilder builder, string connectionName)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        var connectionString = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException(
                $"Connection string '{connectionName}' is missing. Set ConnectionStrings__{connectionName} or run through the Aspire AppHost.");

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.TryAddScoped<AuditingInterceptor>();

        builder.Services.AddDbContext<TContext>((services, options) =>
        {
            options.UseSqlServer(connectionString, sql =>
            {
                sql.MigrationsHistoryTable("__EFMigrationsHistory", "migrations");
                sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
            });
            options.AddInterceptors(services.GetRequiredService<AuditingInterceptor>());
            if (builder.Environment.IsDevelopment())
            {
                options.EnableDetailedErrors();
            }
        });

        builder.Services.AddHealthChecks()
            .AddSqlServer(connectionString, name: $"sqlserver-{connectionName}", tags: ["ready"]);

        return builder;
    }

    /// <summary>
    /// Applies pending EF Core migrations at start-up when Database:MigrateOnStartup is true (default in Development).
    /// In production run the generated SQL scripts instead.
    /// </summary>
    public static async Task MigrateDatabaseAsync<TContext>(this WebApplication app, CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(app);
        var migrate = app.Configuration.GetValue("Database:MigrateOnStartup", app.Environment.IsDevelopment());
        if (!migrate)
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(PersistenceExtensions));
        logger.LogInformation("Applying migrations for {DbContext}", typeof(TContext).Name);
        await context.Database.MigrateAsync(cancellationToken);
    }
}
