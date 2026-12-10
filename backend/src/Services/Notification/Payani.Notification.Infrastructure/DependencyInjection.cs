using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Notification.Application;
using Payani.Notification.Infrastructure.Email;
using Payani.Notification.Infrastructure.Jobs;
using Payani.Notification.Infrastructure.Messaging;
using Payani.Notification.Infrastructure.Persistence;
using Payani.Notification.Infrastructure.Push;
using Payani.Notification.Infrastructure.Sms;

namespace Payani.Notification.Infrastructure;

public static class DependencyInjection
{
    public const string ServiceName = "notification";
    public const string DatabaseConnectionName = "notifydb";

    public static IHostApplicationBuilder AddNotificationInfrastructure(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.AddPayaniSqlServer<NotificationDbContext>(DatabaseConnectionName);
        builder.Services.AddScoped<INotificationDbContext>(services => services.GetRequiredService<NotificationDbContext>());
        builder.AddPayaniMessaging<NotificationDbContext>(ServiceName, bus =>
        {
            bus.AddConsumer<OtpRequestedConsumer>();
            bus.AddConsumer<BookingConfirmedConsumer>();
            bus.AddConsumer<BookingCancelledConsumer>();
            bus.AddConsumer<TripStartedConsumer>();
            bus.AddConsumer<HireQuoteReceivedConsumer>();
            bus.AddConsumer<PayoutPaidConsumer>();
            bus.AddConsumer<UserRegisteredConsumer>();
            bus.AddConsumer<OwnerApprovedConsumer>();
            bus.AddConsumer<DriverApprovedConsumer>();
        });

        builder.Services.AddOptions<NotificationOptions>()
            .Bind(builder.Configuration.GetSection(NotificationOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        AddSms(builder);
        AddPush(builder);
        AddEmail(builder);

        builder.Services.AddOptions<NotificationJobOptions>().Bind(builder.Configuration.GetSection(JobOptions.SectionName));
        builder.AddPayaniHangfire(ServiceName, DatabaseConnectionName);

        return builder;
    }

    private static bool AllowsLogProviders(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");

    private static void AddSms(IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(SmsOptions.SectionName);
        builder.Services.AddOptions<SmsOptions>()
            .Bind(section)
            .Validate(options => options.Provider != SmsProvider.Log || AllowsLogProviders(builder.Environment), "Sms:Provider=Log is only allowed in Development. Configure Text.lk.")
            .Validate(options => options.Provider != SmsProvider.TextLk || !string.IsNullOrWhiteSpace(options.TextLk.ApiKey), "Sms:TextLk:ApiKey is missing. Set it with user-secrets or the Sms__TextLk__ApiKey environment variable.")
            .Validate(options => options.Provider != SmsProvider.TextLk || options.TextLk.SenderId.Length is > 0 and <= 11, "Sms:TextLk:SenderId must be the approved sender id (1 to 11 characters).")
            .ValidateOnStart();

        if (section.GetValue(nameof(SmsOptions.Provider), SmsProvider.TextLk) == SmsProvider.Log)
        {
            builder.Services.AddSingleton<ISmsSender, LoggingSmsSender>();
            return;
        }

        builder.Services.AddHttpClient<ISmsSender, TextLkSmsSender>((services, http) =>
        {
            var options = services.GetRequiredService<IOptions<SmsOptions>>().Value.TextLk;
            http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
    }

    private static void AddPush(IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(PushOptions.SectionName);
        builder.Services.AddOptions<PushOptions>().Bind(section).ValidateDataAnnotations().ValidateOnStart();
        if (section.GetValue(nameof(PushOptions.Provider), PushProvider.Expo) == PushProvider.Log)
        {
            builder.Services.AddSingleton<IPushSender, LoggingPushSender>();
            return;
        }

        builder.Services.AddHttpClient<IPushSender, ExpoPushSender>((services, http) =>
        {
            var options = services.GetRequiredService<IOptions<PushOptions>>().Value;
            http.BaseAddress = new Uri(options.ExpoBaseUrl.TrimEnd('/') + "/");
            http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        });
    }

    private static void AddEmail(IHostApplicationBuilder builder)
    {
        var section = builder.Configuration.GetSection(EmailOptions.SectionName);
        builder.Services.AddOptions<EmailOptions>()
            .Bind(section)
            .ValidateDataAnnotations()
            .Validate(options => options.Provider != EmailProvider.Smtp || !string.IsNullOrWhiteSpace(options.Host), "Email:Host is missing. Set the SMTP server, or Email:Provider=Log in Development.")
            .Validate(options => options.Provider != EmailProvider.Log || AllowsLogProviders(builder.Environment), "Email:Provider=Log is only allowed in Development.")
            .ValidateOnStart();

        if (section.GetValue(nameof(EmailOptions.Provider), EmailProvider.Smtp) == EmailProvider.Log)
        {
            builder.Services.AddSingleton<IEmailSender, LoggingEmailSender>();
        }
        else
        {
            builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
        }
    }
}
