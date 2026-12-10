using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;

namespace Payani.Booking.Application.Saga;

/// <summary>
/// The booking side of the booking-payment saga (choreography over RabbitMQ):
/// BookingCreated → Payment Service takes the money → PaymentSucceeded confirms, PaymentFailed or the hold running
/// out releases the seats. A trip cancelled by its operator cancels every booking with a full refund.
/// Every handler is safe to run twice: the inbox drops repeats and each step checks the booking's state first.
/// </summary>
public sealed partial class BookingSaga(
    IBookingDbContext db,
    BookingLifecycle lifecycle,
    ISeatHoldStore holds,
    IOptions<BookingOptions> options,
    TimeProvider time,
    ILogger<BookingSaga> logger)
{
    public const string ExpiredReason = "Payment was not completed in time.";
    public const string PaymentFailedReason = "Payment failed.";
    public const string LatePaymentReason = "Payment arrived after the seats were released.";

    public async Task OnPaymentSucceededAsync(PaymentSucceeded message, CancellationToken cancellationToken)
    {
        var booking = await LoadAsync(message.BookingId, cancellationToken);
        if (booking is null)
        {
            LogUnknownBooking(message.BookingId, nameof(PaymentSucceeded));
            return;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (booking.Status == BookingStatus.Pending)
        {
            await lifecycle.ConfirmAsync(booking, paid: true, now, cancellationToken);
            var holdId = booking.HoldId;
            await db.SaveChangesAsync(cancellationToken);
            await ReleaseHoldAsync(holdId, cancellationToken);
            return;
        }

        // The money came after the hold expired or the customer cancelled: the seats may be sold again, so
        // the whole payment goes back.
        var refund = booking.AcceptLatePayment();
        if (refund > 0)
        {
            LogLatePayment(booking.Reference, refund);
            await lifecycle.RequestRefundAsync(booking, refund, LatePaymentReason, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task OnPaymentFailedAsync(PaymentFailed message, CancellationToken cancellationToken)
    {
        var booking = await LoadAsync(message.BookingId, cancellationToken);
        if (booking is not { Status: BookingStatus.Pending })
        {
            return;
        }

        var holdId = booking.HoldId;
        await lifecycle.ExpireAsync(booking, string.IsNullOrWhiteSpace(message.Reason) ? PaymentFailedReason : message.Reason, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await ReleaseHoldAsync(holdId, cancellationToken);
    }

    /// <summary>Expires card bookings whose hold (plus a short grace for a payment in flight) has run out.</summary>
    public async Task<int> ExpireOverdueAsync(CancellationToken cancellationToken)
    {
        var cutoff = time.GetUtcNow().UtcDateTime.AddMinutes(-options.Value.PaymentGraceMinutes);
        var overdue = await db.Bookings
            .Include(booking => booking.Passengers)
            .Include(booking => booking.Seats)
            .AsSplitQuery()
            .Where(booking => booking.Status == BookingStatus.Pending && booking.HoldExpiresAt != null && booking.HoldExpiresAt < cutoff)
            .OrderBy(booking => booking.HoldExpiresAt)
            .Take(200)
            .ToListAsync(cancellationToken);
        var holdIds = new List<Guid>();
        foreach (var booking in overdue)
        {
            if (booking.HoldId is { } holdId)
            {
                holdIds.Add(holdId);
            }

            await lifecycle.ExpireAsync(booking, ExpiredReason, cancellationToken);
        }

        if (overdue.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            foreach (var holdId in holdIds)
            {
                await holds.ReleaseAsync(holdId, cancellationToken);
            }

            LogExpired(overdue.Count);
        }

        return overdue.Count;
    }

    public async Task OnTripCreatedAsync(TripCreated message, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == message.TripId, cancellationToken);
        if (inventory is null)
        {
            db.TripInventory.Add(new TripInventory(message.TripId, message.OwnerId, message.RouteId, message.TripType, message.FromCity, message.ToCity, message.DepartureUtc, message.SeatCount, message.SeatPrice, message.Currency));
        }
        else
        {
            inventory.UpdatePrice(message.SeatPrice);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>The operator or Payani cancelled the trip: every live booking is cancelled and paid money is returned in full.</summary>
    public async Task OnTripCancelledAsync(TripCancelled message, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == message.TripId, cancellationToken);
        inventory?.Cancel();
        var bookings = await db.Bookings
            .Include(booking => booking.Passengers)
            .Include(booking => booking.Seats)
            .AsSplitQuery()
            .Where(booking => booking.TripId == message.TripId && (booking.Status == BookingStatus.Pending || booking.Status == BookingStatus.Confirmed))
            .ToListAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;
        var reason = string.IsNullOrWhiteSpace(message.Reason) ? "The trip was cancelled by the operator." : $"Trip cancelled: {message.Reason}";
        if (reason.Length > 300)
        {
            reason = reason[..300];
        }

        var holdIds = bookings.Where(booking => booking.HoldId is not null).Select(booking => booking.HoldId!.Value).ToList();
        foreach (var booking in bookings)
        {
            await lifecycle.CancelAsync(booking, message.CancelledByUserId, reason, booking.FullRefundDue(), now, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var holdId in holdIds)
        {
            await holds.ReleaseAsync(holdId, cancellationToken);
        }

        LogTripCancelled(message.TripId, bookings.Count);
    }

    /// <summary>The trip left: no more seats are sold. Hires have no inventory row and need nothing here.</summary>
    public async Task OnTripStartedAsync(TripStarted message, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == message.TripId, cancellationToken);
        if (inventory is { Status: InventoryStatus.Open or InventoryStatus.Closed })
        {
            inventory.MarkDeparted();
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>The trip ended: its confirmed bookings become Completed, so customers can rate it.</summary>
    public async Task OnTripCompletedAsync(TripCompleted message, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == message.TripId, cancellationToken);
        if (inventory is not null && inventory.Status != InventoryStatus.Cancelled)
        {
            inventory.MarkCompleted();
        }

        var bookings = await db.Bookings
            .Where(booking => booking.TripId == message.TripId && booking.Status == BookingStatus.Confirmed)
            .ToListAsync(cancellationToken);
        foreach (var booking in bookings)
        {
            booking.Complete();
        }

        await db.SaveChangesAsync(cancellationToken);
        LogTripCompleted(message.TripId, bookings.Count);
    }

    public async Task OnPaymentSettingsChangedAsync(PaymentSettingsChanged message, CancellationToken cancellationToken)
    {
        var settings = await db.Settings.FirstOrDefaultAsync(cancellationToken);
        if (settings is null)
        {
            db.Settings.Add(new BookingSettings(message.CashEnabled, message.PayHereEnabled, message.CashLimitPerBooking, message.OccurredAtUtc));
        }
        else
        {
            settings.Update(message.CashEnabled, message.PayHereEnabled, message.CashLimitPerBooking, message.OccurredAtUtc);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private Task<Domain.Booking?> LoadAsync(Guid bookingId, CancellationToken cancellationToken) =>
        db.Bookings.Include(booking => booking.Passengers).Include(booking => booking.Seats).AsSplitQuery().FirstOrDefaultAsync(booking => booking.Id == bookingId, cancellationToken);

    private async Task ReleaseHoldAsync(Guid? holdId, CancellationToken cancellationToken)
    {
        if (holdId is { } id)
        {
            await holds.ReleaseAsync(id, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Event} for unknown booking {BookingId} ignored")]
    private partial void LogUnknownBooking(Guid bookingId, string @event);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Late payment for booking {Reference}: refunding {Amount}")]
    private partial void LogLatePayment(string reference, decimal amount);

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} unpaid bookings")]
    private partial void LogExpired(int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trip {TripId} cancelled: {Count} bookings cancelled")]
    private partial void LogTripCancelled(Guid tripId, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Trip {TripId} completed: {Count} bookings completed")]
    private partial void LogTripCompleted(Guid tripId, int count);
}
