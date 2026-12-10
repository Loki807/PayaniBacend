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

/// <summary>
/// The driver (or owner) started the trip: Booking Service stops selling seats and Tracking Service starts taking GPS.
/// Published by Trip Service for scheduled trips and by Booking Service for private and airport hires, whose trip
/// id is the accepted quote's id. VehicleId is null for a fixed-price airport transfer.
/// </summary>
public sealed record TripStarted(
    Guid TripId,
    Guid OwnerId,
    Guid? VehicleId,
    Guid? DriverId,
    TripType TripType,
    DateTime StartedAtUtc) : IntegrationEvent;

/// <summary>The driver (or owner) ended the trip: bookings become Completed and live tracking stops.</summary>
public sealed record TripCompleted(
    Guid TripId,
    Guid OwnerId,
    Guid? DriverId,
    TripType TripType,
    DateTime CompletedAtUtc) : IntegrationEvent;
