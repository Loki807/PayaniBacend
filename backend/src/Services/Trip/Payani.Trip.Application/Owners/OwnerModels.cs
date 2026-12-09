using FluentValidation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Owners;

public sealed record OwnerVehicleResponse(Guid VehicleId, string RegistrationNumber, VehicleType VehicleType, int SeatCount, bool HasAirConditioning, bool IsActive);

public sealed record OwnerDriverResponse(Guid DriverId, string FullName, string PhoneNumber);

/// <summary>What the owner can schedule: their approved vehicles and drivers as Trip Service knows them.</summary>
public sealed record OwnerFleetResponse(Guid OwnerId, string BusinessName, bool IsActive, IReadOnlyList<OwnerVehicleResponse> Vehicles, IReadOnlyList<OwnerDriverResponse> Drivers);

public sealed record CreateScheduleRequest(
    Guid RouteId,
    Guid VehicleId,
    Guid SeatLayoutId,
    TripType TripType,
    TimeOnly DepartureTimeLocal,
    int DurationMinutes,
    DaysOfWeek Days,
    DateOnly ValidFrom,
    DateOnly? ValidTo,
    decimal SeatPrice,
    bool HasAirConditioning,
    Guid? DefaultDriverId);

public sealed record UpdateScheduleRequest(
    TimeOnly DepartureTimeLocal,
    int DurationMinutes,
    DaysOfWeek Days,
    DateOnly? ValidTo,
    decimal SeatPrice,
    bool HasAirConditioning,
    Guid? DefaultDriverId);

public sealed record ChangePriceRequest(decimal SeatPrice);

public sealed record AssignDriverRequest(Guid DriverId);

public sealed record SetFareRequest(Guid FromStopId, Guid ToStopId, decimal Price);

public sealed record CreateTransferRateRequest(Guid AirportStopId, Guid? DestinationStopId, string Destination, VehicleType VehicleType, int MaxPassengers, decimal Price, bool HasAirConditioning);

public sealed record TransferRateResponse(Guid Id, Guid OwnerId, string OperatorName, Guid AirportStopId, string AirportName, Guid? DestinationStopId, string Destination, VehicleType VehicleType, int MaxPassengers, decimal Price, bool HasAirConditioning, bool IsActive);

internal sealed class CreateScheduleRequestValidator : AbstractValidator<CreateScheduleRequest>
{
    public CreateScheduleRequestValidator()
    {
        RuleFor(request => request.RouteId).NotEmpty();
        RuleFor(request => request.VehicleId).NotEmpty();
        RuleFor(request => request.SeatLayoutId).NotEmpty();
        RuleFor(request => request.TripType).Must(type => type is TripType.Bus or TripType.SharedVan)
            .WithMessage("Schedules are for buses and shared vans.");
        RuleFor(request => request.DurationMinutes).InclusiveBetween(15, 24 * 60);
        RuleFor(request => request.Days).NotEqual(DaysOfWeek.None).WithMessage("Pick at least one day.")
            .Must(days => (days & ~DaysOfWeek.Daily) == 0).WithMessage("Unknown day.");
        RuleFor(request => request.SeatPrice).GreaterThan(0).LessThanOrEqualTo(100_000);
        RuleFor(request => request.ValidTo).GreaterThanOrEqualTo(request => request.ValidFrom).When(request => request.ValidTo is not null);
    }
}

internal sealed class UpdateScheduleRequestValidator : AbstractValidator<UpdateScheduleRequest>
{
    public UpdateScheduleRequestValidator()
    {
        RuleFor(request => request.DurationMinutes).InclusiveBetween(15, 24 * 60);
        RuleFor(request => request.Days).NotEqual(DaysOfWeek.None).WithMessage("Pick at least one day.")
            .Must(days => (days & ~DaysOfWeek.Daily) == 0).WithMessage("Unknown day.");
        RuleFor(request => request.SeatPrice).GreaterThan(0).LessThanOrEqualTo(100_000);
    }
}

internal sealed class ChangePriceRequestValidator : AbstractValidator<ChangePriceRequest>
{
    public ChangePriceRequestValidator()
    {
        RuleFor(request => request.SeatPrice).GreaterThan(0).LessThanOrEqualTo(100_000);
    }
}

internal sealed class SetFareRequestValidator : AbstractValidator<SetFareRequest>
{
    public SetFareRequestValidator()
    {
        RuleFor(request => request.FromStopId).NotEmpty();
        RuleFor(request => request.ToStopId).NotEmpty().NotEqual(request => request.FromStopId);
        RuleFor(request => request.Price).GreaterThan(0);
    }
}

internal sealed class CreateTransferRateRequestValidator : AbstractValidator<CreateTransferRateRequest>
{
    public CreateTransferRateRequestValidator()
    {
        RuleFor(request => request.AirportStopId).NotEmpty();
        RuleFor(request => request.Destination).NotEmpty().MaximumLength(120);
        RuleFor(request => request.VehicleType).IsInEnum();
        RuleFor(request => request.MaxPassengers).InclusiveBetween(1, 60);
        RuleFor(request => request.Price).GreaterThan(0).LessThanOrEqualTo(500_000);
    }
}
