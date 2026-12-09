using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Listing;

public sealed record ScheduleResponse(
    Guid Id,
    Guid OwnerId,
    string OperatorName,
    Guid RouteId,
    string RouteName,
    Guid VehicleId,
    string? VehicleRegistration,
    Guid SeatLayoutId,
    string SeatLayoutName,
    TripType TripType,
    TimeOnly DepartureTimeLocal,
    int DurationMinutes,
    DaysOfWeek Days,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    decimal SeatPrice,
    bool HasAirConditioning,
    Guid? DefaultDriverId,
    string? DefaultDriverName,
    bool IsActive);

public sealed record ScheduleListQuery(Guid? OwnerId = null, Guid? RouteId = null, bool? IsActive = null, int Page = 1, int PageSize = 20);

public sealed record TripListItem(
    Guid Id,
    Guid OwnerId,
    string OperatorName,
    Guid RouteId,
    string RouteName,
    Guid? ScheduleId,
    TripType TripType,
    DateOnly ServiceDate,
    DateTime DepartureUtc,
    DateTimeOffset DepartureLocal,
    DateTime ArrivalUtc,
    Guid VehicleId,
    string? VehicleRegistration,
    Guid? DriverId,
    string? DriverName,
    decimal SeatPrice,
    int TotalSeats,
    bool HasAirConditioning,
    TripStatus Status,
    string? CancellationReason);

public sealed record TripListQuery(DateOnly? FromDate = null, DateOnly? ToDate = null, TripStatus? Status = null, Guid? RouteId = null, Guid? OwnerId = null, Guid? ScheduleId = null, int Page = 1, int PageSize = 20);
