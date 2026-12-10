using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Tracking.Application;
using Payani.Tracking.Infrastructure.Bookings;
using Payani.Tracking.Infrastructure.Jobs;
using Payani.Tracking.Infrastructure.Messaging;
using Payani.Tracking.Infrastructure.Persistence;

namespace Payani.Tracking.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "tracking";
    public const string DatabaseConnectionName = "trackingdb";

    public static IHostApplicationBuilder AddTrackingInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<TrackingDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<ITrackingDbContext>(services => services.GetRequiredService<TrackingDbContext>());
        builder.AddPayaniMessaging<TrackingDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<TripStartedConsumer>();
            bus.AddConsumer<TripCompletedConsumer>();
            bus.AddConsumer<TripCancelledConsumer>();
        });

        builder.Services.AddOptions<BookingApiOptions>().Bind(builder.Configuration.GetSection(BookingApiOptions.SectionName));
        builder.Services.AddHttpClient<IBookingAccess, BookingAccessClient>((services, http) =>
        {
            var options = services.GetRequiredService<IOptions<BookingApiOptions>>().Value;
            http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(Math.Max(options.TimeoutSeconds, 2));
        });

        builder.Services.AddOptions<TrackingJobOptions>().Bind(builder.Configuration.GetSection(JobOptions.SectionName));
        builder.AddPayaniHangfire(ServiceName, DatabaseConnectionName);

        return builder;
    }
}
