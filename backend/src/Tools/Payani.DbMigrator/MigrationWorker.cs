using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Payani.Booking.Infrastructure.Persistence;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Identity.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Payment.Infrastructure.Persistence;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.Tracking.Infrastructure.Persistence;
using Payani.Trip.Infrastructure.Persistence;

namespace Payani.DbMigrator;

public sealed class MigratorOptions
{
    public const string SectionName = "Migrator";

    /// <summary>How many days of trips to create from the seeded schedules, starting today (Sri Lanka time). 0 = none.</summary>
    public int DemoTripDays { get; set; }
}

/// <summary>Migrates every database in turn, seeds demo trips when asked, and stops the host. Exit code 1 on failure.</summary>
internal sealed partial class MigrationWorker(
    IServiceProvider services,
    IHostApplicationLifetime lifetime,
    IOptions<MigratorOptions> options,
    ILogger<MigrationWorker> logger) : BackgroundService
{
    private static readonly Type[] Contexts =
    [
        typeof(IdentityDbContext),
        typeof(FleetDbContext),
        typeof(TripDbContext),
        typeof(BookingDbContext),
        typeof(PaymentDbContext),
        typeof(TrackingDbContext),
        typeof(NotificationDbContext),
        typeof(ReportingDbContext),
    ];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await using var scope = services.CreateAsyncScope();
            foreach (var contextType in Contexts)
            {
                var context = (DbContext)scope.ServiceProvider.GetRequiredService(contextType);
                var pending = (await context.Database.GetPendingMigrationsAsync(stoppingToken)).ToList();
                LogMigrating(contextType.Name, pending.Count);
                await context.Database.MigrateAsync(stoppingToken);
            }

            if (options.Value.DemoTripDays > 0)
            {
                var seeder = scope.ServiceProvider.GetRequiredService<DemoTripSeeder>();
                var (trips, inventory) = await seeder.SeedAsync(options.Value.DemoTripDays, stoppingToken);
                LogDemoTrips(trips, inventory, options.Value.DemoTripDays);
            }

            LogDone(stopwatch.Elapsed.TotalSeconds);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception);
            Environment.ExitCode = 1;
        }
        finally
        {
            lifetime.StopApplication();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrating {DbContext}: {Pending} pending migration(s)")]
    private partial void LogMigrating(string dbContext, int pending);

    [LoggerMessage(Level = LogLevel.Information, Message = "Created {Trips} demo trip(s) and {Inventory} booking inventory row(s) for the next {Days} day(s)")]
    private partial void LogDemoTrips(int trips, int inventory, int days);

    [LoggerMessage(Level = LogLevel.Information, Message = "All databases are up to date ({Seconds:F1} s)")]
    private partial void LogDone(double seconds);

    [LoggerMessage(Level = LogLevel.Critical, Message = "Database migration failed")]
    private partial void LogFailed(Exception exception);
}
