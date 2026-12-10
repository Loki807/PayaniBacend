using MassTransit;
using Payani.Booking.Application.Saga;
using Payani.BuildingBlocks.Contracts.Events;

namespace Payani.Booking.Infrastructure.Messaging;

// Thin MassTransit adapters: the inbox drops repeated messages and BookingSaga does the work.

public sealed class TripCreatedConsumer(BookingSaga saga) : IConsumer<TripCreated>
{
    public Task Consume(ConsumeContext<TripCreated> context) => saga.OnTripCreatedAsync(context.Message, context.CancellationToken);
}

public sealed class TripCancelledConsumer(BookingSaga saga) : IConsumer<TripCancelled>
{
    public Task Consume(ConsumeContext<TripCancelled> context) => saga.OnTripCancelledAsync(context.Message, context.CancellationToken);
}

public sealed class TripStartedConsumer(BookingSaga saga) : IConsumer<TripStarted>
{
    public Task Consume(ConsumeContext<TripStarted> context) => saga.OnTripStartedAsync(context.Message, context.CancellationToken);
}

public sealed class TripCompletedConsumer(BookingSaga saga) : IConsumer<TripCompleted>
{
    public Task Consume(ConsumeContext<TripCompleted> context) => saga.OnTripCompletedAsync(context.Message, context.CancellationToken);
}

public sealed class PaymentSucceededConsumer(BookingSaga saga) : IConsumer<PaymentSucceeded>
{
    public Task Consume(ConsumeContext<PaymentSucceeded> context) => saga.OnPaymentSucceededAsync(context.Message, context.CancellationToken);
}

public sealed class PaymentFailedConsumer(BookingSaga saga) : IConsumer<PaymentFailed>
{
    public Task Consume(ConsumeContext<PaymentFailed> context) => saga.OnPaymentFailedAsync(context.Message, context.CancellationToken);
}

public sealed class PaymentSettingsChangedConsumer(BookingSaga saga) : IConsumer<PaymentSettingsChanged>
{
    public Task Consume(ConsumeContext<PaymentSettingsChanged> context) => saga.OnPaymentSettingsChangedAsync(context.Message, context.CancellationToken);
}
