using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>A trip was created and opened for booking. Published by Trip Service.</summary>
public sealed record TripCreated(
    Guid TripId,
    Guid RouteId,
    Guid OwnerId,
    Guid VehicleId,
    TripType TripType,
    string FromCity,
    string ToCity,
    DateTime DepartureUtc,
    int SeatCount,
    decimal SeatPrice,
    string Currency) : IntegrationEvent;

/// <summary>A trip was cancelled by its owner or an admin. Booking Service cancels and refunds its bookings.</summary>
public sealed record TripCancelled(
    Guid TripId,
    Guid OwnerId,
    string Reason,
    Guid CancelledByUserId) : IntegrationEvent;

/// <summary>The driver started the trip. Published by Tracking Service.</summary>
public sealed record TripStarted(
    Guid TripId,
    Guid DriverId,
    DateTime StartedAtUtc) : IntegrationEvent;

/// <summary>The driver ended the trip. Published by Tracking Service; Payment Service books the owner's earnings.</summary>
public sealed record TripCompleted(
    Guid TripId,
    Guid DriverId,
    DateTime CompletedAtUtc) : IntegrationEvent;
