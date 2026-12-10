using MassTransit;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Reporting.Application.Events;

namespace Payani.Reporting.Infrastructure.Messaging;

// Thin MassTransit adapters: the inbox drops repeated messages and ReportingEventHandler does the work.

public sealed class BookingConfirmedConsumer(ReportingEventHandler handler) : IConsumer<BookingConfirmed>
{
    public Task Consume(ConsumeContext<BookingConfirmed> context) => handler.OnBookingConfirmedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingCancelledConsumer(ReportingEventHandler handler) : IConsumer<BookingCancelled>
{
    public Task Consume(ConsumeContext<BookingCancelled> context) => handler.OnBookingCancelledAsync(context.Message, context.CancellationToken);
}

public sealed class RefundIssuedConsumer(ReportingEventHandler handler) : IConsumer<RefundIssued>
{
    public Task Consume(ConsumeContext<RefundIssued> context) => handler.OnRefundIssuedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingCommissionChangedConsumer(ReportingEventHandler handler) : IConsumer<BookingCommissionChanged>
{
    public Task Consume(ConsumeContext<BookingCommissionChanged> context) => handler.OnCommissionChangedAsync(context.Message, context.CancellationToken);
}

public sealed class TripCreatedConsumer(ReportingEventHandler handler) : IConsumer<TripCreated>
{
    public Task Consume(ConsumeContext<TripCreated> context) => handler.OnTripCreatedAsync(context.Message, context.CancellationToken);
}
