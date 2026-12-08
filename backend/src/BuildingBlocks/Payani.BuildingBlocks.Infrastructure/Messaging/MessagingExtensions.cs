using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Payani.BuildingBlocks.Infrastructure.Messaging;

public static class MessagingExtensions
{
    /// <summary>
    /// Adds MassTransit with RabbitMQ and the EF Core transactional outbox stored in <typeparamref name="TContext"/>.
    /// Messages published or sent inside a request are saved with <c>SaveChangesAsync</c> and delivered by a
    /// background worker after the transaction commits. Consumers get an inbox, so duplicates are ignored.
    /// </summary>
    public static IHostApplicationBuilder AddPayaniMessaging<TContext>(
        this IHostApplicationBuilder builder,
        string serviceName,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var options = builder.Configuration.GetSection(MessagingOptions.SectionName).Get<MessagingOptions>() ?? new MessagingOptions();
        options.EndpointPrefix ??= serviceName;

        builder.Services.AddMassTransit(bus =>
        {
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(options.EndpointPrefix, includeNamespace: false));

            bus.AddEntityFrameworkOutbox<TContext>(outbox =>
            {
                outbox.UseSqlServer();
                outbox.UseBusOutbox();
                outbox.QueryDelay = TimeSpan.FromSeconds(1);
                outbox.DuplicateDetectionWindow = TimeSpan.FromMinutes(30);
            });

            bus.AddConfigureEndpointsCallback((context, _, endpoint) =>
            {
                endpoint.UseMessageRetry(retry => retry.Exponential(
                    options.RetryCount,
                    TimeSpan.FromMilliseconds(200),
                    TimeSpan.FromSeconds(10),
                    TimeSpan.FromMilliseconds(500)));
                endpoint.UseEntityFrameworkOutbox<TContext>(context);
            });

            configureConsumers?.Invoke(bus);

            ConfigureTransport(bus, builder.Configuration, options);
        });

        return builder;
    }

    /// <summary>
    /// Adds MassTransit without a database outbox, for services that only publish non-transactional events
    /// (for example the gateway or Tracking Service's high-frequency GPS updates).
    /// </summary>
    public static IHostApplicationBuilder AddPayaniMessagingWithoutOutbox(
        this IHostApplicationBuilder builder,
        string serviceName,
        Action<IBusRegistrationConfigurator>? configureConsumers = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        var options = builder.Configuration.GetSection(MessagingOptions.SectionName).Get<MessagingOptions>() ?? new MessagingOptions();
        options.EndpointPrefix ??= serviceName;

        builder.Services.AddMassTransit(bus =>
        {
            bus.SetEndpointNameFormatter(new KebabCaseEndpointNameFormatter(options.EndpointPrefix, includeNamespace: false));
            bus.AddConfigureEndpointsCallback((_, _, endpoint) =>
                endpoint.UseMessageRetry(retry => retry.Exponential(
                    options.RetryCount,
                    TimeSpan.FromMilliseconds(200),
                    TimeSpan.FromSeconds(10),
                    TimeSpan.FromMilliseconds(500))));
            configureConsumers?.Invoke(bus);
            ConfigureTransport(bus, builder.Configuration, options);
        });

        return builder;
    }

    private static void ConfigureTransport(IBusRegistrationConfigurator bus, IConfiguration configuration, MessagingOptions options)
    {
        if (options.Transport == MessagingTransport.InMemory)
        {
            bus.UsingInMemory((context, cfg) => cfg.ConfigureEndpoints(context));
            return;
        }

        var connectionString = configuration.GetConnectionString(options.ConnectionName)
            ?? throw new InvalidOperationException(
                $"Connection string '{options.ConnectionName}' is missing. Set ConnectionStrings__{options.ConnectionName} to an amqp:// URI.");

        bus.UsingRabbitMq((context, cfg) =>
        {
            cfg.Host(new Uri(connectionString));
            cfg.ConfigureEndpoints(context);
        });
    }
}
