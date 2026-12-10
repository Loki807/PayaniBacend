using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Infrastructure.Holds;
using Payani.Booking.Infrastructure.Jobs;
using Payani.Booking.Infrastructure.Messaging;
using Payani.Booking.Infrastructure.Persistence;
using Payani.Booking.Infrastructure.Trips;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Caching;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Booking.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "booking";
    public const string DatabaseConnectionName = "bookingdb";

    public static IHostApplicationBuilder AddBookingInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddOptions<BookingOptions>()
            .Bind(builder.Configuration.GetSection(BookingOptions.SectionName))
            .Validate(options => options.HoldMinutes is >= 2 and <= 30, "Booking:HoldMinutes must be between 2 and 30.")
            .Validate(options => options.MaxSeatsPerBooking is >= 1 and <= 50, "Booking:MaxSeatsPerBooking must be between 1 and 50.")
            .Validate(options => options.PaymentGraceMinutes is >= 0 and <= 30, "Booking:PaymentGraceMinutes must be between 0 and 30.")
            .ValidateOnStart();

        builder.AddPayaniSqlServer<BookingDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<IBookingDbContext>(services => services.GetRequiredService<BookingDbContext>());
        builder.AddPayaniMessaging<BookingDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<TripCreatedConsumer>();
            bus.AddConsumer<TripCancelledConsumer>();
            bus.AddConsumer<TripStartedConsumer>();
            bus.AddConsumer<TripCompletedConsumer>();
            bus.AddConsumer<PaymentSucceededConsumer>();
            bus.AddConsumer<PaymentFailedConsumer>();
            bus.AddConsumer<PaymentSettingsChangedConsumer>();
        });
        builder.Services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();

        builder.AddPayaniRedis();
        builder.Services.AddSingleton<ISeatHoldStore, RedisSeatHoldStore>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddOptions<TripApiOptions>().Bind(builder.Configuration.GetSection(TripApiOptions.SectionName));
        builder.Services.AddHttpClient<ITripCatalog, TripCatalogClient>((services, http) =>
        {
            var options = services.GetRequiredService<IOptions<TripApiOptions>>().Value;
            http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(Math.Max(options.TimeoutSeconds, 2));
        });

        builder.Services.AddOptions<BookingJobOptions>().Bind(builder.Configuration.GetSection(JobOptions.SectionName));
        builder.AddPayaniHangfire(ServiceName, DatabaseConnectionName);

        return builder;
    }
}
