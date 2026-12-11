using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Events;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Bookings;

/// <summary>
/// The state changes every path shares (customer, admin, payment events, the expiry job): seat counts, tickets and
/// the integration events. Callers save the changes; events go out through the outbox with them.
/// </summary>
public sealed class BookingLifecycle(IBookingDbContext db, IIntegrationEventPublisher events)
{
    /// <summary>Confirms a pending booking, issues one QR ticket per passenger and publishes BookingConfirmed.</summary>
    public async Task ConfirmAsync(BookingEntity booking, bool paid, DateTime utcNow, CancellationToken cancellationToken)
    {
        booking.Confirm(utcNow, paid);
        var tickets = booking.Passengers.Select(passenger => new Ticket(booking.Id, passenger.Id, booking.TripId, utcNow)).ToList();
        db.Tickets.AddRange(tickets);

        var lead = booking.Passengers.First();
        await events.PublishAsync(
            new BookingConfirmed(
                booking.Id,
                booking.Reference,
                booking.TripId,
                booking.OwnerId,
                booking.PayerUserId,
                lead.FullName,
                lead.PhoneNumber,
                booking.Seats.Select(seat => seat.SeatNumber).ToList(),
                booking.DepartureUtc,
                booking.TotalAmount,
                booking.Currency,
                booking.LanguageCode,
                booking.PaymentMethod,
                booking.FromStopName ?? string.Empty,
                booking.ToStopName ?? string.Empty,
                tickets.Select(ticket => ticket.Code).ToList(),
                booking.ContactEmail,
                new BookingFigures(
                    booking.TripType,
                    booking.RouteId,
                    booking.RouteName,
                    booking.OperatorName,
                    booking.Passengers.Count,
                    booking.SeatSubtotal,
                    booking.BookingFee,
                    booking.DiscountAmount)),
            cancellationToken);
    }

    /// <summary>Cancels a pending or confirmed booking, frees its seats, voids its tickets and publishes BookingCancelled.</summary>
    public async Task CancelAsync(BookingEntity booking, Guid? cancelledBy, string reason, decimal refundAmount, DateTime utcNow, CancellationToken cancellationToken)
    {
        var seatNumbers = ActiveSeats(booking);
        booking.Cancel(cancelledBy, reason, refundAmount, utcNow);
        await ReleaseInventoryAsync(booking, cancellationToken);
        var tickets = await db.Tickets.Where(ticket => ticket.BookingId == booking.Id).ToListAsync(cancellationToken);
        foreach (var ticket in tickets)
        {
            ticket.Void();
        }

        await PublishCancelledAsync(booking, seatNumbers, reason, refundAmount, cancellationToken);
    }

    /// <summary>The hold ran out before payment: frees the seats and tells Payment Service to stop waiting.</summary>
    public async Task ExpireAsync(BookingEntity booking, string reason, CancellationToken cancellationToken)
    {
        var seatNumbers = ActiveSeats(booking);
        booking.Expire();
        await ReleaseInventoryAsync(booking, cancellationToken);
        await PublishCancelledAsync(booking, seatNumbers, reason, 0m, cancellationToken);
    }

    /// <summary>Asks Payment Service to return money for a booking that is already closed (a late payment).</summary>
    public Task RequestRefundAsync(BookingEntity booking, decimal amount, string reason, CancellationToken cancellationToken) =>
        PublishCancelledAsync(booking, [], reason, amount, cancellationToken);

    private async Task ReleaseInventoryAsync(BookingEntity booking, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == booking.TripId, cancellationToken);
        inventory?.ReleaseSeats(booking.Passengers.Count);
        if (booking.HireRequestId is { } hireRequestId)
        {
            // A hire's job row and request end with its booking.
            inventory?.Cancel();
            var request = await db.HireRequests.FirstOrDefaultAsync(item => item.Id == hireRequestId, cancellationToken);
            request?.BookingEnded();
        }
    }

    private Task PublishCancelledAsync(BookingEntity booking, IReadOnlyList<string> seatNumbers, string reason, decimal refundAmount, CancellationToken cancellationToken) =>
        events.PublishAsync(
            new BookingCancelled(booking.Id, booking.Reference, booking.TripId, booking.PayerUserId, seatNumbers, reason, refundAmount, booking.Currency),
            cancellationToken);

    private static List<string> ActiveSeats(BookingEntity booking) =>
        booking.Seats.Where(seat => seat.IsActive).Select(seat => seat.SeatNumber).ToList();
}
