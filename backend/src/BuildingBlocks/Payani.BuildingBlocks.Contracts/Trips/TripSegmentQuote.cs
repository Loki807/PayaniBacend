using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.BuildingBlocks.Contracts.Trips;

/// <summary>
/// What Booking Service needs to sell seats on part of a trip, from Trip Service's
/// <c>GET /api/trip/trips/{tripId}/quote</c>: the authoritative fare and booking fee, the seats that can be sold,
/// the pickup and drop points, and the refund rules.
/// </summary>
public sealed record TripSegmentQuote(
    Guid TripId,
    Guid RouteId,
    string RouteName,
    Guid OwnerId,
    string OperatorName,
    TripType TripType,
    VehicleType VehicleType,
    bool IsBookable,
    QuoteStop From,
    QuoteStop To,
    DateTime TripDepartureUtc,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    decimal Fare,
    decimal BookingFeePerSeat,
    string Currency,
    int TotalSeats,
    IReadOnlyList<QuoteSeat> Seats,
    IReadOnlyList<QuoteRefundRule> RefundRules);

/// <summary>The passenger's boarding or leaving stop, with its pickup (or drop) points.</summary>
public sealed record QuoteStop(Guid StopId, string Code, string Name, IReadOnlyList<QuotePoint> Points);

public sealed record QuotePoint(Guid Id, string Name, string? Landmark);

/// <summary>A sellable seat of the trip's layout.</summary>
public sealed record QuoteSeat(string SeatNumber, bool LadiesOnly);

/// <summary>Cancelling at least this many hours before departure returns this percent of the fare.</summary>
public sealed record QuoteRefundRule(int MinHoursBeforeDeparture, decimal RefundPercent);
