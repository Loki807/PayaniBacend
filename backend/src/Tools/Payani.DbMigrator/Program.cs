using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Booking.Infrastructure.Persistence;
using Payani.DbMigrator;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Identity.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Payment.Infrastructure.Persistence;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.ServiceDefaults;
using Payani.Tracking.Infrastructure.Persistence;
using Payani.Trip.Infrastructure.Persistence;

// Applies the EF Core migrations of all eight service databases (with their seed data), optionally creates demo
// trips, then exits. The Aspire AppHost runs it before any service starts; you can also run it on its own.
if (args is ["--write-er-docs", ..])
{
    var erDocsPath = args.Length > 1 ? Path.GetFullPath(args[1]) : ErDiagramWriter.DefaultPath();
    await ErDiagramWriter.WriteAsync(erDocsPath);
    Console.WriteLine($"Wrote {erDocsPath}");
    return;
}

var builder = Host.CreateApplicationBuilder(args);
builder.AddServiceDefaults("dbmigrator");
builder.Services.AddSingleton<ICurrentUser, SystemUser>();

builder.AddPayaniSqlServer<IdentityDbContext>("identitydb");
builder.AddPayaniSqlServer<FleetDbContext>("fleetdb");
builder.AddPayaniSqlServer<TripDbContext>("tripdb");
builder.AddPayaniSqlServer<BookingDbContext>("bookingdb");
builder.AddPayaniSqlServer<PaymentDbContext>("paymentdb");
builder.AddPayaniSqlServer<TrackingDbContext>("trackingdb");
builder.AddPayaniSqlServer<NotificationDbContext>("notifydb");
builder.AddPayaniSqlServer<ReportingDbContext>("reportdb");

builder.Services.AddScoped<TripGenerator>();
builder.Services.AddScoped<DemoTripSeeder>();
builder.Services.Configure<MigratorOptions>(builder.Configuration.GetSection(MigratorOptions.SectionName));
builder.Services.AddHostedService<MigrationWorker>();

await builder.Build().RunAsync();
