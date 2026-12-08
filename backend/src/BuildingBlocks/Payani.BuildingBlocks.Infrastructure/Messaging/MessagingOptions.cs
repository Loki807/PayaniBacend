namespace Payani.BuildingBlocks.Infrastructure.Messaging;

/// <summary>Bound from the "Messaging" configuration section.</summary>
public sealed class MessagingOptions
{
    public const string SectionName = "Messaging";

    /// <summary>RabbitMq (default) or InMemory (tests and single-process demos).</summary>
    public MessagingTransport Transport { get; set; } = MessagingTransport.RabbitMq;

    /// <summary>Name of the connection string holding the AMQP URI, for example amqp://guest:guest@localhost:5672.</summary>
    public string ConnectionName { get; set; } = "rabbitmq";

    /// <summary>Prefix for queue names so each service gets its own queues, for example "booking".</summary>
    public string? EndpointPrefix { get; set; }

    /// <summary>Immediate retries before a message goes to the error queue.</summary>
    public int RetryCount { get; set; } = 3;
}

public enum MessagingTransport
{
    RabbitMq = 0,
    InMemory = 1,
}
