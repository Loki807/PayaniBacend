using MassTransit;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Notification.Application.Audience;
using Payani.Notification.Application.Events;

namespace Payani.Notification.Infrastructure.Messaging;

// Thin MassTransit adapters: the inbox drops repeated messages and NotificationEventHandler does the work.

public sealed class OtpRequestedConsumer(NotificationEventHandler handler) : IConsumer<OtpRequested>
{
    public Task Consume(ConsumeContext<OtpRequested> context) => handler.OnOtpRequestedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingConfirmedConsumer(NotificationEventHandler handler) : IConsumer<BookingConfirmed>
{
    public Task Consume(ConsumeContext<BookingConfirmed> context) => handler.OnBookingConfirmedAsync(context.Message, context.CancellationToken);
}

public sealed class BookingCancelledConsumer(NotificationEventHandler handler) : IConsumer<BookingCancelled>
{
    public Task Consume(ConsumeContext<BookingCancelled> context) => handler.OnBookingCancelledAsync(context.Message, context.CancellationToken);
}

public sealed class TripStartedConsumer(NotificationEventHandler handler) : IConsumer<TripStarted>
{
    public Task Consume(ConsumeContext<TripStarted> context) => handler.OnTripStartedAsync(context.Message, context.CancellationToken);
}

public sealed class HireQuoteReceivedConsumer(NotificationEventHandler handler) : IConsumer<HireQuoteReceived>
{
    public Task Consume(ConsumeContext<HireQuoteReceived> context) => handler.OnHireQuoteReceivedAsync(context.Message, context.CancellationToken);
}

public sealed class PayoutPaidConsumer(NotificationEventHandler handler) : IConsumer<PayoutPaid>
{
    public Task Consume(ConsumeContext<PayoutPaid> context) => handler.OnPayoutPaidAsync(context.Message, context.CancellationToken);
}

public sealed class UserRegisteredConsumer(AudienceDirectory audience) : IConsumer<UserRegistered>
{
    public Task Consume(ConsumeContext<UserRegistered> context) => audience.OnUserRegisteredAsync(context.Message, context.CancellationToken);
}

public sealed class OwnerApprovedConsumer(AudienceDirectory audience) : IConsumer<OwnerApproved>
{
    public Task Consume(ConsumeContext<OwnerApproved> context) => audience.OnOwnerApprovedAsync(context.Message, context.CancellationToken);
}

public sealed class DriverApprovedConsumer(AudienceDirectory audience) : IConsumer<DriverApproved>
{
    public Task Consume(ConsumeContext<DriverApproved> context) => audience.OnDriverApprovedAsync(context.Message, context.CancellationToken);
}
