namespace Payani.BuildingBlocks.Application.Abstractions;

/// <summary>
/// Publishes integration events through the transactional outbox: the message is stored with the service's own changes
/// and sent to RabbitMQ only after SaveChanges commits.
/// </summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : class;
}
