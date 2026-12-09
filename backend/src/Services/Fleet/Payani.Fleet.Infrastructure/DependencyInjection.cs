using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Infrastructure.Persistence;
using Payani.Fleet.Infrastructure.Storage;

namespace Payani.Fleet.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "fleet";
    public const string DatabaseConnectionName = "fleetdb";

    public static IHostApplicationBuilder AddFleetInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<FleetDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<IFleetDbContext>(services => services.GetRequiredService<FleetDbContext>());
        builder.AddPayaniMessaging<FleetDbContext>(ServiceName);
        builder.Services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();

        builder.Services.AddOptions<DocumentStorageOptions>().Bind(builder.Configuration.GetSection(DocumentStorageOptions.SectionName));
        builder.Services.AddSingleton<IDocumentStorage, LocalDocumentStorage>();
        return builder;
    }
}
