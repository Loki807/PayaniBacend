using Hangfire;
using Hangfire.SqlServer;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Infrastructure.Jobs;
using Payani.Trip.Infrastructure.Messaging;
using Payani.Trip.Infrastructure.Persistence;

namespace Payani.Trip.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "trip";
    public const string DatabaseConnectionName = "tripdb";
    public const string HangfireSchema = "hangfire";

    public static IHostApplicationBuilder AddTripInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<TripDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<ITripDbContext>(services => services.GetRequiredService<TripDbContext>());
        builder.AddPayaniMessaging<TripDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<OwnerApprovedConsumer>();
            bus.AddConsumer<OwnerSuspendedConsumer>();
            bus.AddConsumer<VehicleApprovedConsumer>();
            bus.AddConsumer<VehicleSuspendedConsumer>();
            bus.AddConsumer<DriverApprovedConsumer>();
        });
        builder.Services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();

        builder.Services.AddOptions<TripJobOptions>().Bind(builder.Configuration.GetSection(TripJobOptions.SectionName));
        var jobs = builder.Configuration.GetSection(TripJobOptions.SectionName).Get<TripJobOptions>() ?? new TripJobOptions();
        if (jobs.Enabled)
        {
            var connectionString = builder.Configuration.GetConnectionString(DatabaseConnectionName)!;
            builder.Services.AddHangfire(configuration => configuration
                .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
                .UseSimpleAssemblyNameTypeSerializer()
                .UseRecommendedSerializerSettings()
                .UseSqlServerStorage(
                    () => new SqlConnection(connectionString),
                    new SqlServerStorageOptions
                    {
                        SchemaName = HangfireSchema,
                        PrepareSchemaIfNecessary = true,
                        QueuePollInterval = TimeSpan.FromSeconds(15),
                    }));
            builder.Services.AddHangfireServer(server =>
            {
                server.ServerName = $"{ServiceName}-{Environment.MachineName}";
                server.WorkerCount = 2;
            });
        }

        return builder;
    }
}
