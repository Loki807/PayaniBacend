namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>
/// Base for every event that crosses a service boundary over RabbitMQ. Events are immutable records and
/// are published through the transactional outbox, so they are only sent when the database change commits.
/// </summary>
public abstract record IntegrationEvent
{
    /// <summary>Unique id, used by consumers for idempotency (the inbox de-duplicates on it).</summary>
    public Guid EventId { get; init; } = Guid.NewGuid();

    public DateTime OccurredAtUtc { get; init; } = DateTime.UtcNow;

    /// <summary>Correlates every event of one business flow, for example one booking saga.</summary>
    public Guid? CorrelationId { get; init; }
}
