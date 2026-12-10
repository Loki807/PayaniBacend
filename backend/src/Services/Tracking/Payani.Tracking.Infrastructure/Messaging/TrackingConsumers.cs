using MassTransit;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Tracking.Application;

namespace Payani.Tracking.Infrastructure.Messaging;

// Thin MassTransit adapters: the inbox drops repeated messages and TrackingService does the work.

public sealed class TripStartedConsumer(TrackingService tracking) : IConsumer<TripStarted>
{
    public Task Consume(ConsumeContext<TripStarted> context) => tracking.OnTripStartedAsync(context.Message, context.CancellationToken);
}

public sealed class TripCompletedConsumer(TrackingService tracking) : IConsumer<TripCompleted>
{
    public Task Consume(ConsumeContext<TripCompleted> context) => tracking.OnTripCompletedAsync(context.Message, context.CancellationToken);
}

public sealed class TripCancelledConsumer(TrackingService tracking) : IConsumer<TripCancelled>
{
    public Task Consume(ConsumeContext<TripCancelled> context) => tracking.OnTripCancelledAsync(context.Message, context.CancellationToken);
}
