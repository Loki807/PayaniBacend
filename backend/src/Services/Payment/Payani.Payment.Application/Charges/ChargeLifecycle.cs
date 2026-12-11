using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Charges;

/// <summary>Thrown when an event about a booking arrives before BookingCreated; the message is retried.</summary>
public sealed class ChargeNotReadyException(Guid bookingId)
    : Exception($"Booking {bookingId} is not known to Payment Service yet.");

/// <summary>
/// The payment side of the booking saga: keeps the booking charge in step with Booking Service, writes the
/// operator's ledger (fare, commission, refunds, cash) and queues refunds.
/// </summary>
public sealed partial class ChargeLifecycle(IPaymentDbContext db, IIntegrationEventPublisher events, TimeProvider time, ILogger<ChargeLifecycle> logger)
{
    public async Task OnBookingCreatedAsync(BookingCreated message, CancellationToken cancellationToken)
    {
        if (await db.Charges.AnyAsync(charge => charge.Id == message.BookingId, cancellationToken))
        {
            return;
        }

        db.Charges.Add(new BookingCharge(
            message.BookingId,
            message.BookingReference,
            message.TripId,
            message.OwnerId,
            message.PayerUserId,
            message.TripType,
            message.PaymentMethod,
            message.SeatNumbers.Count,
            message.SeatSubtotal,
            message.BookingFee,
            message.DiscountAmount,
            message.TotalAmount,
            message.Currency,
            message.HoldExpiresAtUtc,
            message.DepartureUtc,
            message.ContactName,
            message.ContactPhone,
            message.ContactEmail,
            message.LanguageCode));
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Posts the fare and commission to the operator's ledger.</summary>
    public async Task OnBookingConfirmedAsync(BookingConfirmed message, CancellationToken cancellationToken)
    {
        var charge = await db.Charges.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken)
            ?? throw new ChargeNotReadyException(message.BookingId);
        var departureDay = DateOnly.FromDateTime(SriLankaTime.ToLocal(charge.DepartureUtc));
        var rates = await db.CommissionRates.AsNoTracking()
            .Where(rate => (rate.OwnerId == null || rate.OwnerId == charge.OwnerId) && (rate.TripType == null || rate.TripType == charge.TripType))
            .ToListAsync(cancellationToken);
        var percent = CommissionRate.Resolve(rates, charge.OwnerId, charge.TripType, departureDay)?.Percent ?? 0m;
        var entries = charge.Confirm(percent, time.GetUtcNow().UtcDateTime);
        if (entries.Count > 0)
        {
            db.Ledger.AddRange(entries);
            await events.PublishAsync(new BookingCommissionChanged(charge.Id, charge.OwnerId, charge.CommissionAmount, Money.Lkr), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Reverses the operator's share for the refunded part and queues the refund itself. A refund for a booking
    /// that was never confirmed (a payment that arrived too late) only queues the refund.
    /// </summary>
    public async Task OnBookingCancelledAsync(BookingCancelled message, CancellationToken cancellationToken)
    {
        var charge = await db.Charges.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken)
            ?? throw new ChargeNotReadyException(message.BookingId);
        var now = time.GetUtcNow().UtcDateTime;
        var entries = charge.Cancel(message.RefundAmount, now);
        db.Ledger.AddRange(entries);
        if (entries.Count > 0)
        {
            var returned = entries.Where(entry => entry.EntryType == LedgerEntryType.Commission).Sum(entry => entry.Amount);
            await events.PublishAsync(new BookingCommissionChanged(charge.Id, charge.OwnerId, charge.CommissionAmount - returned, Money.Lkr), cancellationToken);
        }

        if (message.RefundAmount > 0)
        {
            await QueueRefundAsync(charge, message.RefundAmount, message.Reason, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task OnCashCollectedAsync(BookingCashCollected message, CancellationToken cancellationToken)
    {
        var charge = await db.Charges.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken)
            ?? throw new ChargeNotReadyException(message.BookingId);
        if (charge.RecordCashCollected(message.Amount, message.CollectedAtUtc) is { } entry)
        {
            db.Ledger.Add(entry);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task QueueRefundAsync(BookingCharge charge, decimal amount, string reason, CancellationToken cancellationToken)
    {
        // Refund the payment that paid the booking; for a late payment the booking has none, so take the
        // newest successful one.
        var payments = await db.Payments
            .Where(payment => payment.BookingId == charge.Id && (payment.Status == PaymentStatus.Succeeded || payment.Status == PaymentStatus.PartiallyRefunded))
            .OrderByDescending(payment => payment.CompletedAt)
            .ToListAsync(cancellationToken);
        var payment = payments.FirstOrDefault(item => item.Id == charge.PaidByPaymentId) ?? payments.FirstOrDefault();
        if (payment is null)
        {
            LogNothingToRefund(charge.Reference, amount);
            return;
        }

        var alreadyQueued = await db.Refunds.Where(refund => refund.PaymentId == payment.Id && refund.Status != RefundStatus.Failed).SumAsync(refund => (decimal?)refund.Amount, cancellationToken) ?? 0m;
        var refundable = Math.Min(amount, payment.Amount - alreadyQueued);
        if (refundable <= 0)
        {
            return;
        }

        var text = reason.Length <= 300 ? reason : reason[..300];
        db.Refunds.Add(new Refund(payment.Id, charge.Id, refundable, payment.Currency, text, null));
        charge.RecordRefund(refundable);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Booking {Reference} should be refunded {Amount} but has no successful card payment")]
    private partial void LogNothingToRefund(string reference, decimal amount);
}
