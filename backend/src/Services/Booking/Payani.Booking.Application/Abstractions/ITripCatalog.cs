using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.Application.Abstractions;

/// <summary>A fixed-price airport transfer offered by an owner (Trip Service's transfer rates).</summary>
public sealed record TransferRateInfo(Guid Id, Guid OwnerId, string OperatorName, Guid AirportStopId, string Destination, VehicleType VehicleType, int MaxPassengers, bool HasAirConditioning, decimal Price);

/// <summary>One of the calling owner's approved vehicles.</summary>
public sealed record OwnerVehicleInfo(Guid VehicleId, string RegistrationNumber, VehicleType VehicleType, int SeatCount, bool HasAirConditioning, bool IsActive);

/// <summary>The calling owner's business name and approved vehicles, as Trip Service knows them.</summary>
public sealed record OwnerFleetInfo(Guid OwnerId, string BusinessName, bool IsActive, IReadOnlyList<OwnerVehicleInfo> Vehicles);

/// <summary>Trip Service, over HTTP through service discovery.</summary>
public interface ITripCatalog
{
    /// <summary>Price quote for part of a trip.</summary>
    Task<Result<TripSegmentQuote>> QuoteAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string languageCode, CancellationToken cancellationToken);

    /// <summary>Fixed-price transfers from an airport that take this many passengers.</summary>
    Task<Result<IReadOnlyList<TransferRateInfo>>> TransferRatesAsync(Guid airportStopId, int passengers, string languageCode, CancellationToken cancellationToken);

    /// <summary>Payani's refund rules for a trip type.</summary>
    Task<Result<IReadOnlyList<RefundRule>>> RefundRulesAsync(TripType tripType, CancellationToken cancellationToken);

    /// <summary>The calling owner's fleet, read with the caller's own access token.</summary>
    Task<Result<OwnerFleetInfo>> OwnerFleetAsync(CancellationToken cancellationToken);
}
