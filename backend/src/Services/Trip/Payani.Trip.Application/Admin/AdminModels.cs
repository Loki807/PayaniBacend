using FluentValidation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Admin;

// ---------------- Responses ----------------

public sealed record AdminPickupPointResponse(Guid Id, string NameEn, string NameTa, string NameSi, string? Landmark, decimal Latitude, decimal Longitude, int SortOrder, bool IsActive);

public sealed record AdminStopResponse(Guid Id, string Code, string NameEn, string NameTa, string NameSi, string District, StopType StopType, decimal Latitude, decimal Longitude, string? AirportCode, bool IsActive, IReadOnlyList<AdminPickupPointResponse> PickupPoints);

public sealed record AdminRouteListItem(Guid Id, string Code, string Slug, string Name, Guid FromStopId, string FromStopName, Guid ToStopId, string ToStopName, decimal DistanceKm, int EstimatedDurationMinutes, int StopCount, int ActiveSchedules, bool IsActive);

public sealed record OperatorResponse(Guid OwnerId, string BusinessName, bool IsActive, DateTime UpdatedAt, int Vehicles, int Drivers, int ActiveSchedules);

public sealed record PricingRuleResponse(Guid Id, string Name, Guid? RouteId, string? RouteName, TripType? TripType, DaysOfWeek Days, DateOnly ValidFrom, DateOnly ValidTo, PriceAdjustmentType AdjustmentType, decimal Value, int Priority, bool IsActive);

public sealed record BookingFeeResponse(Guid Id, TripType? TripType, decimal FeePerSeat, DateOnly EffectiveFrom);

public sealed record TripAdminSummary(int ActiveRoutes, int ActiveStops, int ActiveSchedules, int ActiveOperators, int TripsToday, int TripsNext7Days, int CancelledNext7Days, int TripsWithoutDriverNext7Days);

// ---------------- Requests ----------------

public sealed record CreateStopRequest(string Code, NameRequest Name, string District, StopType StopType, decimal Latitude, decimal Longitude, string? AirportCode);

public sealed record UpdateStopRequest(NameRequest Name, string District, StopType StopType, decimal Latitude, decimal Longitude, string? AirportCode);

public sealed record PickupPointRequest(NameRequest Name, string? Landmark, decimal Latitude, decimal Longitude, bool IsActive = true);

public sealed record RouteStopRequest(Guid StopId, int MinutesFromStart, decimal DistanceFromStartKm, bool AllowsPickup = true, bool AllowsDrop = true);

public sealed record CreateRouteRequest(string Code, string? Slug, string Name, Guid FromStopId, Guid ToStopId, decimal DistanceKm, int EstimatedDurationMinutes, IReadOnlyList<RouteStopRequest> Stops);

public sealed record UpdateRouteRequest(string Name, decimal DistanceKm, int EstimatedDurationMinutes);

public sealed record ReplaceRouteStopsRequest(IReadOnlyList<RouteStopRequest> Stops);

public sealed record SeatCellRequest(string Label, int Row, int Column, SeatType SeatType, int Deck = 1, bool IsWindow = false, bool LadiesOnly = false);

public sealed record CreateSeatLayoutRequest(string Name, VehicleType VehicleType, int Rows, int Columns, int Decks, Guid? OwnerId, IReadOnlyList<SeatCellRequest> Cells);

public sealed record CreatePricingRuleRequest(string Name, PriceAdjustmentType AdjustmentType, decimal Value, DateOnly ValidFrom, DateOnly ValidTo, int Priority, Guid? RouteId, TripType? TripType, DaysOfWeek Days = DaysOfWeek.Daily);

public sealed record CreateBookingFeeRequest(TripType? TripType, decimal FeePerSeat, DateOnly EffectiveFrom);

public sealed record PolicyRuleRequest(int MinHoursBeforeDeparture, decimal RefundPercent);

public sealed record CreateCancellationPolicyRequest(string Name, TripType? TripType, bool IsDefault, IReadOnlyList<PolicyRuleRequest> Rules);

// ---------------- Validators ----------------

internal sealed class CreateStopRequestValidator : AbstractValidator<CreateStopRequest>
{
    public CreateStopRequestValidator(IValidator<NameRequest> name)
    {
        RuleFor(request => request.Code).NotEmpty().MaximumLength(10).Matches("^[A-Za-z0-9-]+$").WithMessage("Use letters, digits and dashes, for example JAF.");
        RuleFor(request => request.Name).NotNull().SetValidator(name);
        RuleFor(request => request.District).NotEmpty().MaximumLength(60);
        RuleFor(request => request.StopType).IsInEnum();
        RuleFor(request => request.Latitude).InclusiveBetween(5.5m, 10.2m).WithMessage("The stop must be in Sri Lanka (latitude 5.5 to 10.2).");
        RuleFor(request => request.Longitude).InclusiveBetween(79.4m, 82.1m).WithMessage("The stop must be in Sri Lanka (longitude 79.4 to 82.1).");
        RuleFor(request => request.AirportCode).NotEmpty().Length(3).When(request => request.StopType == StopType.Airport)
            .WithMessage("Airports need their 3-letter IATA code, for example CMB.");
    }
}

internal sealed class UpdateStopRequestValidator : AbstractValidator<UpdateStopRequest>
{
    public UpdateStopRequestValidator(IValidator<NameRequest> name)
    {
        RuleFor(request => request.Name).NotNull().SetValidator(name);
        RuleFor(request => request.District).NotEmpty().MaximumLength(60);
        RuleFor(request => request.StopType).IsInEnum();
        RuleFor(request => request.Latitude).InclusiveBetween(5.5m, 10.2m);
        RuleFor(request => request.Longitude).InclusiveBetween(79.4m, 82.1m);
        RuleFor(request => request.AirportCode).NotEmpty().Length(3).When(request => request.StopType == StopType.Airport);
    }
}

internal sealed class PickupPointRequestValidator : AbstractValidator<PickupPointRequest>
{
    public PickupPointRequestValidator(IValidator<NameRequest> name)
    {
        RuleFor(request => request.Name).NotNull().SetValidator(name);
        RuleFor(request => request.Landmark).MaximumLength(200);
        RuleFor(request => request.Latitude).InclusiveBetween(5.5m, 10.2m);
        RuleFor(request => request.Longitude).InclusiveBetween(79.4m, 82.1m);
    }
}

internal sealed class RouteStopRequestValidator : AbstractValidator<RouteStopRequest>
{
    public RouteStopRequestValidator()
    {
        RuleFor(request => request.StopId).NotEmpty();
        RuleFor(request => request.MinutesFromStart).GreaterThanOrEqualTo(0);
        RuleFor(request => request.DistanceFromStartKm).GreaterThanOrEqualTo(0);
    }
}

internal sealed class CreateRouteRequestValidator : AbstractValidator<CreateRouteRequest>
{
    public CreateRouteRequestValidator(IValidator<RouteStopRequest> stop)
    {
        RuleFor(request => request.Code).NotEmpty().MaximumLength(20).Matches("^[A-Za-z0-9-]+$");
        RuleFor(request => request.Slug).MaximumLength(80).Matches("^[a-z0-9]+(-[a-z0-9]+)*$").When(request => !string.IsNullOrWhiteSpace(request.Slug))
            .WithMessage("Use lower-case words joined by dashes, for example jaffna-to-colombo.");
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.ToStopId).NotEqual(request => request.FromStopId).WithMessage("A route goes between two different stops.");
        RuleFor(request => request.DistanceKm).GreaterThan(0).LessThan(1000);
        RuleFor(request => request.EstimatedDurationMinutes).InclusiveBetween(10, 24 * 60);
        RuleFor(request => request.Stops).NotNull().Must(stops => stops.Count >= 2).WithMessage("List at least the origin and the destination.");
        RuleForEach(request => request.Stops).SetValidator(stop);
    }
}

internal sealed class UpdateRouteRequestValidator : AbstractValidator<UpdateRouteRequest>
{
    public UpdateRouteRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.DistanceKm).GreaterThan(0).LessThan(1000);
        RuleFor(request => request.EstimatedDurationMinutes).InclusiveBetween(10, 24 * 60);
    }
}

internal sealed class ReplaceRouteStopsRequestValidator : AbstractValidator<ReplaceRouteStopsRequest>
{
    public ReplaceRouteStopsRequestValidator(IValidator<RouteStopRequest> stop)
    {
        RuleFor(request => request.Stops).NotNull().Must(stops => stops.Count >= 2).WithMessage("List at least the origin and the destination.");
        RuleForEach(request => request.Stops).SetValidator(stop);
    }
}

internal sealed class CreateSeatLayoutRequestValidator : AbstractValidator<CreateSeatLayoutRequest>
{
    public CreateSeatLayoutRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(80);
        RuleFor(request => request.VehicleType).IsInEnum();
        RuleFor(request => request.Rows).InclusiveBetween(1, 20);
        RuleFor(request => request.Columns).InclusiveBetween(1, 6);
        RuleFor(request => request.Decks).InclusiveBetween(1, 2);
        RuleFor(request => request.Cells).NotNull().Must(cells => cells.Any(cell => cell.SeatType is SeatType.Standard or SeatType.Sleeper))
            .WithMessage("Add at least one seat.");
        RuleForEach(request => request.Cells).ChildRules(cell =>
        {
            cell.RuleFor(item => item.Label).NotEmpty().MaximumLength(10);
            cell.RuleFor(item => item.SeatType).IsInEnum();
        });
    }
}

internal sealed class CreatePricingRuleRequestValidator : AbstractValidator<CreatePricingRuleRequest>
{
    public CreatePricingRuleRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(100);
        RuleFor(request => request.AdjustmentType).IsInEnum();
        RuleFor(request => request.Value).InclusiveBetween(-90m, 200m).When(request => request.AdjustmentType == PriceAdjustmentType.Percent);
        RuleFor(request => request.Value).InclusiveBetween(-50_000m, 50_000m).When(request => request.AdjustmentType == PriceAdjustmentType.FixedAmount);
        RuleFor(request => request.ValidTo).GreaterThanOrEqualTo(request => request.ValidFrom);
        RuleFor(request => request.Priority).InclusiveBetween(0, 1000);
        RuleFor(request => request.Days).NotEqual(DaysOfWeek.None).Must(days => (days & ~DaysOfWeek.Daily) == 0);
    }
}

internal sealed class CreateBookingFeeRequestValidator : AbstractValidator<CreateBookingFeeRequest>
{
    public CreateBookingFeeRequestValidator()
    {
        RuleFor(request => request.FeePerSeat).GreaterThanOrEqualTo(0).LessThanOrEqualTo(5_000);
    }
}

internal sealed class CreateCancellationPolicyRequestValidator : AbstractValidator<CreateCancellationPolicyRequest>
{
    public CreateCancellationPolicyRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(100);
        RuleFor(request => request.Rules).NotNull().NotEmpty()
            .Must(rules => rules.Select(rule => rule.MinHoursBeforeDeparture).Distinct().Count() == rules.Count)
            .WithMessage("Each rule needs a different number of hours.");
        RuleForEach(request => request.Rules).ChildRules(rule =>
        {
            rule.RuleFor(item => item.MinHoursBeforeDeparture).InclusiveBetween(0, 24 * 30);
            rule.RuleFor(item => item.RefundPercent).InclusiveBetween(0m, 100m);
        });
    }
}
