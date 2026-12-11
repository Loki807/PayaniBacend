using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Reporting.Application;
using Payani.Reporting.Infrastructure.Jobs;
using Payani.Reporting.Infrastructure.Messaging;
using Payani.Reporting.Infrastructure.Persistence;

namespace Payani.Reporting.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "reporting";
    public const string DatabaseConnectionName = "reportdb";

    public static IHostApplicationBuilder AddReportingInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<ReportingDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<IReportingDbContext>(services => services.GetRequiredService<ReportingDbContext>());
        builder.AddPayaniMessaging<ReportingDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<BookingConfirmedConsumer>();
            bus.AddConsumer<BookingCancelledConsumer>();
            bus.AddConsumer<RefundIssuedConsumer>();
            bus.AddConsumer<BookingCommissionChangedConsumer>();
            bus.AddConsumer<TripCreatedConsumer>();
        });

        builder.Services.AddOptions<ReportingJobOptions>().Bind(builder.Configuration.GetSection(JobOptions.SectionName));
        builder.AddPayaniHangfire(ServiceName, DatabaseConnectionName);
        return builder;
    }
}
