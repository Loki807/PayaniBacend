namespace Payani.Booking.Application.Abstractions;

/// <summary>
/// Short-lived seat holds (Redis). A hold takes all its seats or none, and runs out by itself after the hold time,
/// so an abandoned checkout never keeps seats.
/// </summary>
public interface ISeatHoldStore
{
    /// <summary>Holds every seat for <paramref name="hold"/>, or none. Returns the seats someone else already holds.</summary>
    Task<IReadOnlyList<string>> TryHoldAsync(SeatHold hold, CancellationToken cancellationToken);

    Task<SeatHold?> GetAsync(Guid holdId, CancellationToken cancellationToken);

    /// <summary>Which of <paramref name="seatNumbers"/> are held right now (by anyone).</summary>
    Task<IReadOnlySet<string>> HeldSeatsAsync(Guid tripId, IReadOnlyCollection<string> seatNumbers, CancellationToken cancellationToken);

    /// <summary>Lets the seats go (only seats still held by this hold), for example after the booking is confirmed.</summary>
    Task ReleaseAsync(Guid holdId, CancellationToken cancellationToken);
}

/// <summary>Seats held for one customer on one trip, for travelling from one stop to another.</summary>
public sealed record SeatHold(
    Guid HoldId,
    Guid TripId,
    Guid UserId,
    Guid FromStopId,
    Guid ToStopId,
    IReadOnlyList<string> SeatNumbers,
    DateTime ExpiresAtUtc);
