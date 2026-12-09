using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Caching;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Auth;
using Payani.Identity.Infrastructure.Background;
using Payani.Identity.Infrastructure.Messaging;
using Payani.Identity.Infrastructure.Otp;
using Payani.Identity.Infrastructure.Persistence;

namespace Payani.Identity.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "identity";
    public const string DatabaseConnectionName = "identitydb";

    public static IHostApplicationBuilder AddIdentityInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<IdentityDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<IIdentityDbContext>(services => services.GetRequiredService<IdentityDbContext>());

        builder.AddPayaniRedis();
        builder.AddPayaniMessaging<IdentityDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<OwnerApprovedConsumer>();
            bus.AddConsumer<DriverApprovedConsumer>();
        });

        builder.Services.AddOptions<OtpOptions>()
            .Bind(builder.Configuration.GetSection(OtpOptions.SectionName))
            .ValidateDataAnnotations()
            .Validate(options => !options.EnableTestNumbers || !builder.Environment.IsProduction(), "Otp:EnableTestNumbers must be false in Production.")
            .ValidateOnStart();

        builder.Services.AddSingleton<IOtpThrottle, RedisOtpThrottle>();
        builder.Services.AddSingleton<IOtpSender, LoggingOtpSender>();
        builder.Services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();
        builder.Services.AddHostedService<IdentityCleanupService>();

        return builder;
    }
}
