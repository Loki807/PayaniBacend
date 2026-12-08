using MassTransit;
using Payani.Identity.Application.Abstractions;

namespace Payani.Identity.Infrastructure.Messaging;

/// <summary>Publishes through MassTransit's scoped publish endpoint, which writes to the EF Core outbox.</summary>
public sealed class OutboxEventPublisher(IPublishEndpoint publishEndpoint) : IIntegrationEventPublisher
{
    public Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : class =>
        publishEndpoint.Publish(integrationEvent, cancellationToken);
}
