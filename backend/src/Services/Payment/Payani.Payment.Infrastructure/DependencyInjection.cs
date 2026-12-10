using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Charges;
using Payani.Payment.Application.Common;
using Payani.Payment.Infrastructure.Jobs;
using Payani.Payment.Infrastructure.Messaging;
using Payani.Payment.Infrastructure.PayHere;
using Payani.Payment.Infrastructure.Persistence;

namespace Payani.Payment.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "payment";
    public const string DatabaseConnectionName = "paymentdb";

    public static IHostApplicationBuilder AddPaymentInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddOptions<PayHereOptions>()
            .Bind(builder.Configuration.GetSection(PayHereOptions.SectionName))
            .PostConfigure(options =>
            {
                // The simulator signs its own notifications, so it only needs a secret for this process.
                if (options.Mode == PayHereMode.Simulator)
                {
                    options.MerchantId = string.IsNullOrWhiteSpace(options.MerchantId) ? "SIMULATOR" : options.MerchantId;
                    options.MerchantSecret = string.IsNullOrWhiteSpace(options.MerchantSecret) ? Convert.ToHexString(RandomNumberGenerator.GetBytes(24)) : options.MerchantSecret;
                }
            })
            .Validate(options => options.MissingForProvider().Count == 0, "PayHere Sandbox/Live mode needs PayHere:MerchantId, PayHere:MerchantSecret and PayHere:NotifyUrl (use user-secrets or environment variables).")
            .Validate(options => builder.Environment.IsDevelopment() || options.Mode != PayHereMode.Simulator || IsTestHost(builder), "The PayHere simulator only runs in Development. Set PayHere:Mode to Sandbox or Live.")
            .ValidateOnStart();

        builder.AddPayaniSqlServer<PaymentDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<IPaymentDbContext>(services => services.GetRequiredService<PaymentDbContext>());
        builder.AddPayaniMessaging<PaymentDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<BookingCreatedConsumer>();
            bus.AddConsumer<BookingConfirmedConsumer>();
            bus.AddConsumer<BookingCancelledConsumer>();
            bus.AddConsumer<BookingCashCollectedConsumer>();
            bus.AddConsumer<OwnerPayeeUpdatedConsumer>();
        });
        builder.Services.AddScoped<IIntegrationEventPublisher, OutboxEventPublisher>();
        builder.Services.AddHttpClient<IPayHereRefunds, PayHereRefundClient>(http => http.Timeout = TimeSpan.FromSeconds(30));

        builder.Services.AddOptions<PaymentJobOptions>().Bind(builder.Configuration.GetSection(JobOptions.SectionName));
        builder.Services.AddScoped<WeeklyPayoutJob>();
        builder.AddPayaniHangfire(ServiceName, DatabaseConnectionName);

        return builder;
    }

    private static bool IsTestHost(IHostApplicationBuilder builder) =>
        string.Equals(builder.Environment.EnvironmentName, "Testing", StringComparison.OrdinalIgnoreCase);
}
