using Microsoft.EntityFrameworkCore;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Application.Fleet;

/// <summary>
/// Boarding in the driver app: the passenger list of a trip, QR ticket scans, boarding by hand, no-shows and cash
/// taken from cash-to-driver passengers. Limited to bookings of the caller's owner (owners and their drivers).
/// </summary>
public sealed class FleetBookingService(
    IBookingDbContext db,
    ICurrentUser currentUser,
    IIntegrationEventPublisher events,
    TimeProvider time)
{
    public const string TicketPrefix = "payani:ticket:";

    private Guid OwnerId => currentUser.OwnerId ?? throw new InvalidOperationException("The Fleet policy guarantees an owner_id claim.");

    /// <summary>Confirmed and completed bookings of the trip; cancelled seats are left out.</summary>
    public async Task<Result<TripManifest>> ManifestAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var bookings = await LiveBookingsAsync(tripId, cancellationToken);
        if (bookings.Count == 0 && !await IsOwnTripAsync(tripId, cancellationToken))
        {
            return BookingErrors.TripNotFound;
        }

        var items = bookings
            .SelectMany(booking => booking.Passengers.Where(passenger => passenger.Status != PassengerStatus.Cancelled).Select(passenger => ToItem(booking, passenger)))
            .OrderBy(item => item.FromStopName, StringComparer.Ordinal)
            .ThenBy(item => SeatSortKey(item.SeatNumber))
            .ThenBy(item => item.FullName, StringComparer.Ordinal)
            .ToList();
        var cash = bookings.Where(booking => booking.PaymentState == PaymentState.CashDue).Sum(booking => booking.TotalAmount);
        return new TripManifest(
            tripId,
            items.Count,
            items.Count(item => item.Status == PassengerStatus.Boarded),
            items.Count(item => item.Status == PassengerStatus.NoShow),
            items.Count(item => item.Status == PassengerStatus.Booked),
            cash,
            Money.Lkr,
            items);
    }

    /// <summary>Checks a QR ticket and boards its passenger.</summary>
    public async Task<Result<ScanResult>> ScanAsync(Guid tripId, ScanTicketRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var code = NormalizeCode(request.Code);
        if (code is null)
        {
            return BookingErrors.TicketNotFound;
        }

        var ticket = await db.Tickets.FirstOrDefaultAsync(candidate => candidate.Code == code, cancellationToken);
        if (ticket is null)
        {
            return BookingErrors.TicketNotFound;
        }

        var booking = await LoadBookingAsync(ticket.BookingId, cancellationToken);
        if (booking is null || booking.OwnerId != OwnerId)
        {
            // Another operator's ticket reads the same as an unknown code.
            return BookingErrors.TicketNotFound;
        }

        if (ticket.TripId != tripId)
        {
            return BookingErrors.TicketWrongTrip;
        }

        if (ticket.IsVoid)
        {
            return BookingErrors.TicketVoid;
        }

        if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.Completed))
        {
            return BookingErrors.TicketNotValid;
        }

        if (ticket.ScannedAt is not null)
        {
            return BookingErrors.TicketAlreadyScanned;
        }

        var passenger = booking.Passengers.Single(candidate => candidate.Id == ticket.PassengerId);
        if (passenger.Status == PassengerStatus.Cancelled)
        {
            return BookingErrors.PassengerNotBoardable;
        }

        var now = time.GetUtcNow().UtcDateTime;
        ticket.Scan(ScannerId, now);
        if (passenger.Status != PassengerStatus.Boarded)
        {
            passenger.Board(now);
        }

        await db.SaveChangesAsync(cancellationToken);
        var cashDue = booking.PaymentState == PaymentState.CashDue ? booking.TotalAmount : 0m;
        var others = booking.Passengers.Count(candidate => candidate.Id != passenger.Id && candidate.Status != PassengerStatus.Cancelled);
        return new ScanResult(ToItem(booking, passenger), cashDue, others);
    }

    /// <summary>Boards a passenger by hand, for example when their phone is flat.</summary>
    public async Task<Result<ManifestPassenger>> BoardAsync(Guid passengerId, CancellationToken cancellationToken)
    {
        var (booking, passenger) = await LoadPassengerAsync(passengerId, cancellationToken);
        if (booking is null || passenger is null)
        {
            return BookingErrors.PassengerNotFound;
        }

        if (booking.Status is not (BookingStatus.Confirmed or BookingStatus.Completed))
        {
            return BookingErrors.TicketNotValid;
        }

        if (passenger.Status == PassengerStatus.Boarded)
        {
            return BookingErrors.PassengerBoarded;
        }

        if (passenger.Status == PassengerStatus.Cancelled)
        {
            return BookingErrors.PassengerNotBoardable;
        }

        passenger.Board(time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return ToItem(booking, passenger);
    }

    /// <summary>Marks a passenger who did not turn up. They can still board later if they arrive.</summary>
    public async Task<Result<ManifestPassenger>> NoShowAsync(Guid passengerId, CancellationToken cancellationToken)
    {
        var (booking, passenger) = await LoadPassengerAsync(passengerId, cancellationToken);
        if (booking is null || passenger is null)
        {
            return BookingErrors.PassengerNotFound;
        }

        if (passenger.Status == PassengerStatus.Boarded)
        {
            return BookingErrors.PassengerBoarded;
        }

        if (passenger.Status == PassengerStatus.Cancelled)
        {
            return BookingErrors.PassengerNotBoardable;
        }

        passenger.MarkNoShow();
        await db.SaveChangesAsync(cancellationToken);
        return ToItem(booking, passenger);
    }

    /// <summary>The driver took the fare in cash: Payment Service records it against the owner's balance.</summary>
    public async Task<Result<TripManifest>> CashCollectedAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        var booking = await LoadBookingAsync(bookingId, cancellationToken);
        if (booking is null || booking.OwnerId != OwnerId)
        {
            return BookingErrors.BookingNotFound;
        }

        if (booking.PaymentMethod != PaymentMethod.CashToDriver || booking.PaymentState != PaymentState.CashDue)
        {
            return BookingErrors.NotCashDue;
        }

        booking.MarkCashCollected();
        await events.PublishAsync(new BookingCashCollected(booking.Id, booking.OwnerId, booking.TotalAmount, booking.Currency, time.GetUtcNow().UtcDateTime), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await ManifestAsync(booking.TripId, cancellationToken);
    }

    /// <summary>Reads "payani:ticket:CODE" or a bare code; null when it cannot be a ticket code.</summary>
    public static string? NormalizeCode(string? scanned)
    {
        if (string.IsNullOrWhiteSpace(scanned))
        {
            return null;
        }

        var code = scanned.Trim();
        if (code.StartsWith(TicketPrefix, StringComparison.OrdinalIgnoreCase))
        {
            code = code[TicketPrefix.Length..];
        }

        code = code.ToUpperInvariant();
        return code.Length == 24 && code.All(Uri.IsHexDigit) ? code : null;
    }

    private Guid ScannerId => currentUser.DriverId ?? currentUser.RequireUserId();

    private async Task<List<BookingEntity>> LiveBookingsAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        return await db.Bookings
            .Include(booking => booking.Passengers)
            .AsSplitQuery()
            .Where(booking => booking.TripId == tripId && booking.OwnerId == ownerId
                && (booking.Status == BookingStatus.Confirmed || booking.Status == BookingStatus.Completed))
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> IsOwnTripAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        return await db.TripInventory.AnyAsync(trip => trip.Id == tripId && trip.OwnerId == ownerId, cancellationToken)
            || await db.Bookings.AnyAsync(booking => booking.TripId == tripId && booking.OwnerId == ownerId, cancellationToken);
    }

    private Task<BookingEntity?> LoadBookingAsync(Guid bookingId, CancellationToken cancellationToken) =>
        db.Bookings.Include(booking => booking.Passengers).FirstOrDefaultAsync(booking => booking.Id == bookingId, cancellationToken);

    private async Task<(BookingEntity? Booking, BookingPassenger? Passenger)> LoadPassengerAsync(Guid passengerId, CancellationToken cancellationToken)
    {
        var bookingId = await db.Passengers.Where(passenger => passenger.Id == passengerId).Select(passenger => (Guid?)passenger.BookingId).FirstOrDefaultAsync(cancellationToken);
        if (bookingId is null)
        {
            return (null, null);
        }

        var booking = await LoadBookingAsync(bookingId.Value, cancellationToken);
        return booking is null || booking.OwnerId != OwnerId
            ? (null, null)
            : (booking, booking.Passengers.Single(passenger => passenger.Id == passengerId));
    }

    private static ManifestPassenger ToItem(BookingEntity booking, BookingPassenger passenger) => new(
        passenger.Id,
        booking.Id,
        booking.Reference,
        passenger.FullName,
        passenger.PhoneNumber,
        passenger.Gender,
        passenger.SeatNumber,
        passenger.Status,
        passenger.BoardedAt,
        booking.FromStopName,
        booking.ToStopName,
        booking.PickupPointName,
        booking.PickupAddress,
        booking.FlightNumber,
        booking.PaymentMethod,
        booking.PaymentState,
        booking.PaymentState == PaymentState.CashDue ? booking.TotalAmount : 0m,
        booking.ContactName,
        booking.ContactPhone);

    /// <summary>Seat "2" before "10", and "A1" style numbers after plain numbers.</summary>
    private static (int, string) SeatSortKey(string? seat) =>
        int.TryParse(seat, out var number) ? (number, string.Empty) : (int.MaxValue, seat ?? string.Empty);
}
