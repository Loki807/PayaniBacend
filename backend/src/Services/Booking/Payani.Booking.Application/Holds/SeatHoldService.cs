using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Trips;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Application.Holds;

/// <summary>
/// Step one of booking: the seat map and the 10-minute seat hold. A seat is free when no active booking has it
/// (BookingDb is the final word) and no other customer holds it (Redis).
/// </summary>
public sealed class SeatHoldService(
    IBookingDbContext db,
    ISeatHoldStore holds,
    ITripCatalog catalog,
    IIntegrationEventPublisher events,
    IOptions<BookingOptions> options,
    TimeProvider time)
{
    public async Task<Result<SeatMapResponse>> SeatMapAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string language, CancellationToken cancellationToken)
    {
        var quote = await catalog.QuoteAsync(tripId, fromStopId, toStopId, language, cancellationToken);
        if (quote.IsFailure)
        {
            return quote.Error;
        }

        var seats = quote.Value.Seats;
        var booked = await BookedSeatsAsync(tripId, cancellationToken);
        var held = await holds.HeldSeatsAsync(tripId, seats.Select(seat => seat.SeatNumber).ToList(), cancellationToken);
        var states = seats.Select(seat => new SeatState(
            seat.SeatNumber,
            booked.Contains(seat.SeatNumber) ? SeatStatus.Booked : held.Contains(seat.SeatNumber) ? SeatStatus.Held : SeatStatus.Available,
            seat.LadiesOnly)).ToList();
        return new SeatMapResponse(tripId, seats.Count, quote.Value.IsBookable ? states.Count(state => state.Status == SeatStatus.Available) : 0, states);
    }

    public async Task<Result<HoldResponse>> HoldAsync(Guid userId, CreateHoldRequest request, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var settings = options.Value;
        var wanted = request.SeatNumbers?.Select(seat => seat.Trim().ToUpperInvariant()).Where(seat => seat.Length > 0).Distinct().ToList() ?? [];
        var count = wanted.Count > 0 ? wanted.Count : request.SeatCount ?? 0;
        if (count < 1 || count > settings.MaxSeatsPerBooking)
        {
            return BookingErrors.TooManySeats;
        }

        var quoteResult = await catalog.QuoteAsync(request.TripId, request.FromStopId, request.ToStopId, language, cancellationToken);
        if (quoteResult.IsFailure)
        {
            return quoteResult.Error;
        }

        var quote = quoteResult.Value;
        if (!quote.IsBookable)
        {
            return BookingErrors.TripNotBookable;
        }

        var inventory = await EnsureInventoryAsync(quote, cancellationToken);
        if (inventory.Status != InventoryStatus.Open)
        {
            return BookingErrors.TripNotBookable;
        }

        var sellable = quote.Seats.Select(seat => seat.SeatNumber).ToList();
        if (wanted.Except(sellable, StringComparer.OrdinalIgnoreCase).Any())
        {
            return BookingErrors.SeatsUnknown;
        }

        var booked = await BookedSeatsAsync(request.TripId, cancellationToken);
        var held = await holds.HeldSeatsAsync(request.TripId, sellable, cancellationToken);
        if (wanted.Count == 0)
        {
            // Shared vans and quick bookings: the next free seats in layout order.
            wanted = sellable.Where(seat => !booked.Contains(seat) && !held.Contains(seat)).Take(count).ToList();
            if (wanted.Count < count)
            {
                return BookingErrors.NotEnoughSeats;
            }
        }
        else if (wanted.Any(seat => booked.Contains(seat) || held.Contains(seat)))
        {
            return BookingErrors.SeatsTaken;
        }

        if (count > inventory.AvailableSeats)
        {
            return BookingErrors.NotEnoughSeats;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var hold = new SeatHold(Guid.NewGuid(), quote.TripId, userId, quote.From.StopId, quote.To.StopId, wanted, now.AddMinutes(settings.HoldMinutes));
        var conflicts = await holds.TryHoldAsync(hold, cancellationToken);
        if (conflicts.Count > 0)
        {
            return BookingErrors.SeatsTaken;
        }

        await events.PublishAsync(new SeatsHeld(hold.HoldId, hold.TripId, userId, hold.SeatNumbers, hold.ExpiresAtUtc), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(hold, quote, now);
    }

    public async Task<Result> ReleaseAsync(Guid userId, Guid holdId, CancellationToken cancellationToken)
    {
        var hold = await holds.GetAsync(holdId, cancellationToken);
        if (hold is null || hold.UserId != userId)
        {
            return BookingErrors.HoldNotFound;
        }

        await holds.ReleaseAsync(holdId, cancellationToken);
        return Result.Success();
    }

    internal static HoldResponse ToResponse(SeatHold hold, TripSegmentQuote quote, DateTime now)
    {
        var seats = hold.SeatNumbers.Count;
        var subtotal = quote.Fare * seats;
        var fee = quote.BookingFeePerSeat * seats;
        return new HoldResponse(
            hold.HoldId,
            hold.TripId,
            hold.SeatNumbers,
            hold.ExpiresAtUtc,
            Math.Max(0, (int)(hold.ExpiresAtUtc - now).TotalSeconds),
            new HoldPrice(quote.From.Name, quote.To.Name, quote.DepartureUtc, SriLankaTime.ToLocalOffset(quote.DepartureUtc), quote.Fare, quote.BookingFeePerSeat, subtotal, fee, subtotal + fee, quote.Currency));
    }

    private async Task<HashSet<string>> BookedSeatsAsync(Guid tripId, CancellationToken cancellationToken) =>
        (await db.BookedSeats.AsNoTracking()
            .Where(seat => seat.TripId == tripId && seat.IsActive)
            .Select(seat => seat.SeatNumber)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The local trip copy normally comes from the TripCreated event; when a customer is faster than the event,
    /// it is made from the quote (the event then finds it and changes nothing).
    /// </summary>
    private async Task<TripInventory> EnsureInventoryAsync(TripSegmentQuote quote, CancellationToken cancellationToken)
    {
        var inventory = await db.TripInventory.FirstOrDefaultAsync(item => item.Id == quote.TripId, cancellationToken);
        if (inventory is not null)
        {
            return inventory;
        }

        var names = quote.RouteName.Split(" to ", 2, StringSplitOptions.TrimEntries);
        inventory = new TripInventory(
            quote.TripId,
            quote.OwnerId,
            quote.RouteId,
            quote.TripType,
            Truncate(names[0], 60),
            Truncate(names.Length > 1 ? names[1] : quote.To.Name, 60),
            quote.TripDepartureUtc,
            quote.TotalSeats,
            quote.Fare,
            quote.Currency);
        db.TripInventory.Add(inventory);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // The TripCreated event added it at the same moment: use that row.
            db.TripInventory.Entry(inventory).State = EntityState.Detached;
            inventory = await db.TripInventory.FirstAsync(item => item.Id == quote.TripId, cancellationToken);
        }

        return inventory;
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];
}
