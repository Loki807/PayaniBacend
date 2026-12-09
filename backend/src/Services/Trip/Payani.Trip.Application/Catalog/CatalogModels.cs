using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Catalog;

public sealed record StopResponse(Guid Id, string Code, string Name, string District, StopType StopType, decimal Latitude, decimal Longitude, string? AirportCode);

public sealed record StopRef(Guid Id, string Code, string Name);

public sealed record RouteSummary(Guid Id, string Code, string Slug, string Name, StopRef From, StopRef To, decimal DistanceKm, int EstimatedDurationMinutes);

public sealed record RouteStopResponse(int Sequence, StopRef Stop, int MinutesFromStart, decimal DistanceFromStartKm, bool AllowsPickup, bool AllowsDrop);

public sealed record RouteDetail(RouteSummary Route, IReadOnlyList<RouteStopResponse> Stops);

public sealed record TripSearchQuery(Guid FromStopId, Guid ToStopId, DateOnly Date, TripType? TripType = null, bool? AirConditioned = null);

/// <summary>
/// One search result. Departure and arrival are at the passenger's own stops; <see cref="DepartureLocal"/> and
/// <see cref="ArrivalLocal"/> are Sri Lanka time with offset.
/// </summary>
public sealed record TripSearchResult(
    Guid TripId,
    Guid RouteId,
    string RouteName,
    Guid OwnerId,
    string OperatorName,
    TripType TripType,
    VehicleType VehicleType,
    bool HasAirConditioning,
    StopRef From,
    StopRef To,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    DateTimeOffset DepartureLocal,
    DateTimeOffset ArrivalLocal,
    int DurationMinutes,
    decimal Fare,
    decimal BookingFeePerSeat,
    string Currency,
    int TotalSeats);

public sealed record PickupPointResponse(Guid Id, string Name, string? Landmark, decimal Latitude, decimal Longitude);

public sealed record TripStopResponse(int Sequence, StopRef Stop, DateTime TimeUtc, DateTimeOffset TimeLocal, bool AllowsPickup, bool AllowsDrop, IReadOnlyList<PickupPointResponse> PickupPoints);

public sealed record SeatCellResponse(string SeatNumber, int Deck, int Row, int Column, SeatType SeatType, bool IsWindow, bool IsBookable, bool LadiesOnly);

public sealed record SeatLayoutResponse(Guid Id, string Name, VehicleType VehicleType, int Rows, int Columns, int Decks, int SeatCount, IReadOnlyList<SeatCellResponse> Cells);

public sealed record PolicyRuleResponse(int MinHoursBeforeDeparture, decimal RefundPercent);

public sealed record CancellationPolicyResponse(Guid Id, string Name, TripType? TripType, bool IsDefault, IReadOnlyList<PolicyRuleResponse> Rules);

public sealed record FareResponse(Guid FromStopId, Guid ToStopId, decimal Price);

public sealed record TripDetail(
    Guid TripId,
    Guid RouteId,
    string RouteName,
    Guid OwnerId,
    string OperatorName,
    TripType TripType,
    VehicleType VehicleType,
    string? VehicleRegistration,
    bool HasAirConditioning,
    TripStatus Status,
    bool IsBookable,
    DateTime DepartureUtc,
    DateTime ArrivalUtc,
    decimal SeatPrice,
    decimal BookingFeePerSeat,
    string Currency,
    int TotalSeats,
    string? Notes,
    IReadOnlyList<TripStopResponse> Stops,
    IReadOnlyList<FareResponse> Fares,
    SeatLayoutResponse SeatLayout,
    CancellationPolicyResponse? CancellationPolicy);

public sealed record TransferQuery(Guid AirportStopId, Guid? DestinationStopId = null, int Passengers = 1);

public sealed record TransferOption(Guid Id, Guid OwnerId, string OperatorName, StopRef Airport, Guid? DestinationStopId, string Destination, VehicleType VehicleType, int MaxPassengers, bool HasAirConditioning, decimal Price, string Currency);
