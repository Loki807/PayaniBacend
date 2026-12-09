namespace Payani.Booking.Application.Holds;

/// <summary>
/// Hold seats on a trip for travelling from one stop to another (the route's ends when left out). Give the seat
/// numbers picked on the seat map, or only a count to get the next free seats (shared vans).
/// </summary>
public sealed record CreateHoldRequest(Guid TripId, Guid? FromStopId, Guid? ToStopId, IReadOnlyList<string>? SeatNumbers, int? SeatCount);

public sealed record HoldResponse(
    Guid HoldId,
    Guid TripId,
    IReadOnlyList<string> SeatNumbers,
    DateTime ExpiresAtUtc,
    int SecondsLeft,
    HoldPrice Price);

/// <summary>Price of the held seats. Promo codes are applied when the booking is made.</summary>
public sealed record HoldPrice(
    string FromStopName,
    string ToStopName,
    DateTime DepartureUtc,
    DateTimeOffset DepartureLocal,
    decimal FarePerSeat,
    decimal BookingFeePerSeat,
    decimal SeatSubtotal,
    decimal BookingFee,
    decimal Total,
    string Currency);

public enum SeatStatus
{
    Available = 1,
    /// <summary>Someone is checking out with this seat right now.</summary>
    Held = 2,
    Booked = 3,
}

public sealed record SeatState(string SeatNumber, SeatStatus Status, bool LadiesOnly);

/// <summary>Live seat availability; the seat positions come from the trip's seat layout in Trip Service.</summary>
public sealed record SeatMapResponse(Guid TripId, int TotalSeats, int AvailableSeats, IReadOnlyList<SeatState> Seats);
