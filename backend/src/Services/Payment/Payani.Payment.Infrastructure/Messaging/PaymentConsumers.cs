using MassTransit;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Payment.Application.Charges;

namespace Payani.Payment.Infrastructure.Messaging;

// Thin MassTransit adapters over ChargeLifecycle. ChargeNotReadyException (an event that overtook BookingCreated)
// is retried by the endpoint's retry policy.

public sealed class BookingCreatedConsumer(ChargeLifecycle charges) : IConsumer<BookingCreated>
{
    public Task Consume(ConsumeContext<BookingCreated> context) => charges.OnBookingCreatedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingConfirmedConsumer(ChargeLifecycle charges) : IConsumer<BookingConfirmed>
{
    public Task Consume(ConsumeContext<BookingConfirmed> context) => charges.OnBookingConfirmedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingCancelledConsumer(ChargeLifecycle charges) : IConsumer<BookingCancelled>
{
    public Task Consume(ConsumeContext<BookingCancelled> context) => charges.OnBookingCancelledAsync(context.Message, context.CancellationToken);
}

public sealed class BookingCashCollectedConsumer(ChargeLifecycle charges) : IConsumer<BookingCashCollected>
{
    public Task Consume(ConsumeContext<BookingCashCollected> context) => charges.OnCashCollectedAsync(context.Message, context.CancellationToken);
}

public sealed class OwnerPayeeUpdatedConsumer(Payani.Payment.Application.Payouts.PayeeDirectory payees) : IConsumer<OwnerPayeeUpdated>
{
    public Task Consume(ConsumeContext<OwnerPayeeUpdated> context) => payees.OnOwnerPayeeUpdatedAsync(context.Message, context.CancellationToken);
}
