using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Reporting.Application.Reports;
using Payani.Reporting.Domain;

namespace Payani.Reporting.Application.Events;

/// <summary>
/// Builds ReportDb from integration events. Every handler is safe to run twice: facts are keyed by booking id and the
/// day's totals are recalculated from the facts rather than added to.
/// </summary>
public sealed class ReportingEventHandler(IReportingDbContext db, DailySalesBuilder dailySales, TimeProvider time)
{
    public async Task OnBookingConfirmedAsync(BookingConfirmed message, CancellationToken cancellationToken)
    {
        // The commission for this booking can be handled at the same moment; see OnCommissionChangedAsync.
        await db.LockBookingAsync(message.BookingId, cancellationToken);
        if (await db.BookingFacts.AnyAsync(fact => fact.Id == message.BookingId, cancellationToken))
        {
            return;
        }

        // Messages published before Phase 8 carry no figures; the total is then all fare.
        var figures = message.Figures ?? new BookingFigures(
            TripType: BuildingBlocks.Contracts.Common.TripType.Bus,
            RouteId: null,
            RouteName: $"{message.FromStopName} → {message.ToStopName}",
            OperatorName: null,
            PassengerCount: message.SeatNumbers.Count,
            SeatSubtotal: message.TotalAmount,
            BookingFee: 0m,
            DiscountAmount: 0m);

        var pending = await db.PendingCommissions.FirstOrDefaultAsync(item => item.BookingId == message.BookingId, cancellationToken);
        var fact = new BookingFact(
            message.BookingId,
            message.BookingReference,
            message.TripId,
            figures.RouteId,
            message.OwnerId,
            figures.TripType,
            message.PaymentMethod,
            DateOnly.FromDateTime(SriLankaTime.ToLocal(message.DepartureUtc)),
            message.OccurredAtUtc,
            Math.Max(figures.PassengerCount, 1),
            figures.SeatSubtotal,
            figures.BookingFee,
            figures.DiscountAmount,
            pending?.Amount ?? 0m,
            Shorten(figures.RouteName),
            Shorten(figures.OperatorName));
        db.BookingFacts.Add(fact);
        if (pending is not null)
        {
            db.PendingCommissions.Remove(pending);
        }

        await db.SaveChangesAsync(cancellationToken);
        await dailySales.RecalculateAsync(fact.BookedDate, fact.OwnerId, fact.TripType, cancellationToken);
    }

    public async Task OnBookingCancelledAsync(BookingCancelled message, CancellationToken cancellationToken)
    {
        // Pending bookings that expire or fail were never sales; only confirmed bookings have a fact.
        var fact = await db.BookingFacts.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken);
        if (fact is null || fact.IsCancelled)
        {
            return;
        }

        fact.MarkCancelled(message.OccurredAtUtc);
        await db.SaveChangesAsync(cancellationToken);
        await dailySales.RecalculateAsync(fact.BookedDate, fact.OwnerId, fact.TripType, cancellationToken);
    }

    /// <summary>Refunds are counted when PayHere has paid them back, not when they are promised.</summary>
    public async Task OnRefundIssuedAsync(RefundIssued message, CancellationToken cancellationToken)
    {
        var fact = await db.BookingFacts.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken);
        if (fact is null)
        {
            return;
        }

        fact.AddRefund(message.Amount);
        await db.SaveChangesAsync(cancellationToken);
        await dailySales.RecalculateAsync(fact.BookedDate, fact.OwnerId, fact.TripType, cancellationToken);
    }

    public async Task OnCommissionChangedAsync(BookingCommissionChanged message, CancellationToken cancellationToken)
    {
        // Payment Service publishes this right after BookingConfirmed. Without the lock both handlers could run in
        // parallel, each miss the other's uncommitted row, and leave the fact with no commission.
        await db.LockBookingAsync(message.BookingId, cancellationToken);
        var fact = await db.BookingFacts.FirstOrDefaultAsync(item => item.Id == message.BookingId, cancellationToken);
        if (fact is null)
        {
            // Payment Service can be faster than Booking Service's BookingConfirmed reaching us; keep it until then.
            var pending = await db.PendingCommissions.FirstOrDefaultAsync(item => item.BookingId == message.BookingId, cancellationToken);
            if (pending is null)
            {
                db.PendingCommissions.Add(new PendingCommission(message.BookingId, message.CommissionAmount, time.GetUtcNow().UtcDateTime));
            }
            else
            {
                pending.Update(message.CommissionAmount, time.GetUtcNow().UtcDateTime);
            }

            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        fact.SetCommission(message.CommissionAmount);
        await db.SaveChangesAsync(cancellationToken);
        await dailySales.RecalculateAsync(fact.BookedDate, fact.OwnerId, fact.TripType, cancellationToken);
    }

    public async Task OnTripCreatedAsync(TripCreated message, CancellationToken cancellationToken)
    {
        var route = await db.Routes.FirstOrDefaultAsync(item => item.RouteId == message.RouteId, cancellationToken);
        if (route is null)
        {
            db.Routes.Add(new ReportRoute(message.RouteId, message.FromCity, message.ToCity));
        }
        else if (route.FromCity != message.FromCity || route.ToCity != message.ToCity)
        {
            route.Rename(message.FromCity, message.ToCity);
        }
        else
        {
            return;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private static string? Shorten(string? text) => text is { Length: > 100 } ? text[..100] : text;
}
