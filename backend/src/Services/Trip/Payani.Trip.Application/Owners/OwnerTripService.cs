using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Scheduling;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Owners;

/// <summary>
/// The owner's side of Trip Service: schedules for their approved vehicles, the trips generated from them (price,
/// driver, part-route fares, cancellation) and airport transfer rates. The owner id comes from the JWT.
/// </summary>
public sealed class OwnerTripService(
    ITripDbContext db,
    ICurrentUser currentUser,
    TripListing listing,
    TripCommands commands,
    CatalogService catalog,
    IValidator<CreateScheduleRequest> createScheduleValidator,
    IValidator<UpdateScheduleRequest> updateScheduleValidator,
    IValidator<ChangePriceRequest> priceValidator,
    IValidator<SetFareRequest> fareValidator,
    IValidator<ReasonRequest> reasonValidator,
    IValidator<CreateTransferRateRequest> transferValidator)
{
    private Guid OwnerId => currentUser.OwnerId ?? throw new InvalidOperationException("The Owner policy guarantees an owner_id claim.");

    public async Task<OwnerFleetResponse> FleetAsync(CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        var operatorRow = await db.Operators.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == ownerId, cancellationToken);
        var vehicles = await db.FleetVehicles.AsNoTracking()
            .Where(vehicle => vehicle.OwnerId == ownerId)
            .OrderBy(vehicle => vehicle.RegistrationNumber)
            .Select(vehicle => new OwnerVehicleResponse(vehicle.VehicleId, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.SeatCount, vehicle.HasAirConditioning, vehicle.IsActive))
            .ToListAsync(cancellationToken);
        var drivers = await db.FleetDrivers.AsNoTracking()
            .Where(driver => driver.OwnerId == ownerId)
            .OrderBy(driver => driver.FullName)
            .Select(driver => new OwnerDriverResponse(driver.DriverId, driver.FullName, driver.PhoneNumber))
            .ToListAsync(cancellationToken);
        return new OwnerFleetResponse(ownerId, operatorRow?.BusinessName ?? string.Empty, operatorRow?.IsActive ?? false, vehicles, drivers);
    }

    /// <summary>Payani's standard layouts plus the owner's own.</summary>
    public async Task<IReadOnlyList<SeatLayoutResponse>> SeatLayoutsAsync(CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        var layouts = await db.SeatLayouts.AsNoTracking()
            .Include(layout => layout.Seats)
            .Where(layout => layout.OwnerId == null || layout.OwnerId == ownerId)
            .OrderBy(layout => layout.VehicleType).ThenBy(layout => layout.Name)
            .ToListAsync(cancellationToken);
        return layouts.Select(CatalogService.ToResponse).ToList();
    }

    // ---------------- Schedules ----------------

    public Task<PagedResult<ScheduleResponse>> ListSchedulesAsync(Guid? routeId, bool? isActive, int page, int pageSize, CancellationToken cancellationToken) =>
        listing.SchedulesAsync(new ScheduleListQuery(OwnerId, routeId, isActive, page, pageSize), cancellationToken);

    public async Task<Result<ScheduleResponse>> GetScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await FindScheduleAsync(scheduleId, cancellationToken);
        return schedule is null ? TripErrors.ScheduleNotFound : await listing.ScheduleAsync(schedule, cancellationToken);
    }

    public async Task<Result<ScheduleResponse>> CreateScheduleAsync(CreateScheduleRequest request, CancellationToken cancellationToken)
    {
        if (await createScheduleValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var ownerId = OwnerId;
        if (!await IsActiveOperatorAsync(ownerId, cancellationToken))
        {
            return TripErrors.NotAnOperator;
        }

        var route = await db.Routes.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.RouteId, cancellationToken);
        if (route is null)
        {
            return TripErrors.RouteNotFound;
        }

        if (!route.IsActive)
        {
            return TripErrors.RouteInactive;
        }

        var vehicle = await db.FleetVehicles.AsNoTracking()
            .FirstOrDefaultAsync(item => item.VehicleId == request.VehicleId && item.OwnerId == ownerId && item.IsActive, cancellationToken);
        if (vehicle is null)
        {
            return TripErrors.VehicleNotApproved;
        }

        var expectedVehicle = request.TripType == TripType.Bus ? VehicleType.Bus : VehicleType.Van;
        if (vehicle.VehicleType != expectedVehicle)
        {
            return Error.BusinessRule("schedule.vehicle_type", $"A {TripTypeNames.Describe(request.TripType).ToLowerInvariant()} schedule needs a {expectedVehicle.ToString().ToLowerInvariant()}.");
        }

        if (await CheckLayoutAsync(request.SeatLayoutId, vehicle, ownerId, cancellationToken) is { } layoutError)
        {
            return layoutError;
        }

        if (request.DefaultDriverId is { } driverId && !await OwnsDriverAsync(ownerId, driverId, cancellationToken))
        {
            return TripErrors.DriverNotFound;
        }

        var schedule = new Schedule(
            Guid.NewGuid(),
            ownerId,
            request.RouteId,
            request.VehicleId,
            request.SeatLayoutId,
            request.TripType,
            request.DepartureTimeLocal,
            request.DurationMinutes,
            request.Days,
            request.ValidFrom,
            request.SeatPrice,
            request.HasAirConditioning);
        if (request.ValidTo is { } validTo)
        {
            schedule.End(validTo);
        }

        schedule.AssignDefaultDriver(request.DefaultDriverId);
        db.Schedules.Add(schedule);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.ScheduleAsync(schedule, cancellationToken);
    }

    public async Task<Result<ScheduleResponse>> UpdateScheduleAsync(Guid scheduleId, UpdateScheduleRequest request, CancellationToken cancellationToken)
    {
        if (await updateScheduleValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var schedule = await FindScheduleAsync(scheduleId, cancellationToken);
        if (schedule is null)
        {
            return TripErrors.ScheduleNotFound;
        }

        if (request.DefaultDriverId is { } driverId && !await OwnsDriverAsync(OwnerId, driverId, cancellationToken))
        {
            return TripErrors.DriverNotFound;
        }

        schedule.Update(request.DepartureTimeLocal, request.DurationMinutes, request.Days, request.SeatPrice, request.HasAirConditioning, request.ValidTo);
        schedule.AssignDefaultDriver(request.DefaultDriverId);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.ScheduleAsync(schedule, cancellationToken);
    }

    /// <summary>Stops generating new trips. Trips already generated stay; cancel them one by one if needed.</summary>
    public async Task<Result<ScheduleResponse>> DeactivateScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await FindScheduleAsync(scheduleId, cancellationToken);
        if (schedule is null)
        {
            return TripErrors.ScheduleNotFound;
        }

        schedule.Deactivate();
        await db.SaveChangesAsync(cancellationToken);
        return await listing.ScheduleAsync(schedule, cancellationToken);
    }

    // ---------------- Trips ----------------

    public Task<PagedResult<TripListItem>> ListTripsAsync(TripListQuery query, CancellationToken cancellationToken) =>
        listing.TripsAsync(query with { OwnerId = OwnerId }, cancellationToken);

    public async Task<Result<TripDetail>> GetTripAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        if (!await db.Trips.AnyAsync(trip => trip.Id == tripId && trip.OwnerId == ownerId, cancellationToken))
        {
            return TripErrors.TripNotFound;
        }

        return await catalog.GetTripAsync(tripId, currentUser.LanguageCode, includeUnlisted: true, cancellationToken);
    }

    public async Task<Result<TripListItem>> ChangePriceAsync(Guid tripId, ChangePriceRequest request, CancellationToken cancellationToken)
    {
        if (await priceValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var trip = await FindTripAsync(tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        trip.ChangePrice(request.SeatPrice);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    public async Task<Result<TripListItem>> AssignDriverAsync(Guid tripId, AssignDriverRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var trip = await FindTripAsync(tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        if (!await OwnsDriverAsync(trip.OwnerId, request.DriverId, cancellationToken))
        {
            return TripErrors.DriverNotFound;
        }

        trip.AssignDriver(request.DriverId);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    public async Task<Result<TripListItem>> SetFareAsync(Guid tripId, SetFareRequest request, CancellationToken cancellationToken)
    {
        if (await fareValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var trip = await db.Trips.Include(item => item.Fares).FirstOrDefaultAsync(item => item.Id == tripId && item.OwnerId == OwnerId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        var routeStops = await db.RouteStops.AsNoTracking().Where(stop => stop.RouteId == trip.RouteId).ToListAsync(cancellationToken);
        var from = routeStops.FirstOrDefault(stop => stop.StopId == request.FromStopId);
        var to = routeStops.FirstOrDefault(stop => stop.StopId == request.ToStopId);
        if (from is null || to is null || from.Sequence >= to.Sequence)
        {
            return Error.BusinessRule("fare.stops", "Both stops must be on this route, in travel order.");
        }

        trip.SetFare(request.FromStopId, request.ToStopId, request.Price);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    public async Task<Result<TripListItem>> CancelTripAsync(Guid tripId, ReasonRequest request, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var trip = await FindTripAsync(tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        await commands.CancelAsync(trip, request.Reason, cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    // ---------------- Airport transfer rates ----------------

    public async Task<IReadOnlyList<TransferRateResponse>> ListTransferRatesAsync(CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        var rates = await db.TransferRates.AsNoTracking().Where(rate => rate.OwnerId == ownerId).OrderBy(rate => rate.AirportStopId).ThenBy(rate => rate.Price).ToListAsync(cancellationToken);
        return await commands.ToResponsesAsync(rates, cancellationToken);
    }

    public async Task<Result<TransferRateResponse>> CreateTransferRateAsync(CreateTransferRateRequest request, CancellationToken cancellationToken)
    {
        if (await transferValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var ownerId = OwnerId;
        if (!await IsActiveOperatorAsync(ownerId, cancellationToken))
        {
            return TripErrors.NotAnOperator;
        }

        if (!await db.Stops.AnyAsync(stop => stop.Id == request.AirportStopId && stop.StopType == StopType.Airport, cancellationToken))
        {
            return TripErrors.NotAnAirport;
        }

        if (request.DestinationStopId is { } destinationId && !await db.Stops.AnyAsync(stop => stop.Id == destinationId, cancellationToken))
        {
            return TripErrors.StopNotFound;
        }

        var rate = new TransferRate(Guid.NewGuid(), ownerId, request.AirportStopId, request.DestinationStopId, request.Destination, request.VehicleType, request.MaxPassengers, request.Price, request.HasAirConditioning);
        db.TransferRates.Add(rate);
        await db.SaveChangesAsync(cancellationToken);
        return (await commands.ToResponsesAsync([rate], cancellationToken))[0];
    }

    public async Task<Result<TransferRateResponse>> ChangeTransferPriceAsync(Guid rateId, ChangePriceRequest request, CancellationToken cancellationToken)
    {
        if (await priceValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await UpdateRateAsync(rateId, rate => rate.ChangePrice(request.SeatPrice), cancellationToken);
    }

    public Task<Result<TransferRateResponse>> SetTransferActiveAsync(Guid rateId, bool isActive, CancellationToken cancellationToken) =>
        UpdateRateAsync(rateId, rate => (isActive ? (Action)rate.Activate : rate.Deactivate)(), cancellationToken);

    // ---------------- helpers ----------------

    private async Task<Result<TransferRateResponse>> UpdateRateAsync(Guid rateId, Action<TransferRate> change, CancellationToken cancellationToken)
    {
        var rate = await db.TransferRates.FirstOrDefaultAsync(item => item.Id == rateId && item.OwnerId == OwnerId, cancellationToken);
        if (rate is null)
        {
            return TripErrors.TransferRateNotFound;
        }

        change(rate);
        await db.SaveChangesAsync(cancellationToken);
        return (await commands.ToResponsesAsync([rate], cancellationToken))[0];
    }

    private Task<Schedule?> FindScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        return db.Schedules.FirstOrDefaultAsync(schedule => schedule.Id == scheduleId && schedule.OwnerId == ownerId, cancellationToken);
    }

    private Task<TripEntity?> FindTripAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var ownerId = OwnerId;
        return db.Trips.FirstOrDefaultAsync(trip => trip.Id == tripId && trip.OwnerId == ownerId, cancellationToken);
    }

    private Task<bool> IsActiveOperatorAsync(Guid ownerId, CancellationToken cancellationToken) =>
        db.Operators.AnyAsync(item => item.OwnerId == ownerId && item.IsActive, cancellationToken);

    private Task<bool> OwnsDriverAsync(Guid ownerId, Guid driverId, CancellationToken cancellationToken) =>
        db.FleetDrivers.AnyAsync(driver => driver.DriverId == driverId && driver.OwnerId == ownerId, cancellationToken);

    private async Task<Error?> CheckLayoutAsync(Guid layoutId, FleetVehicle vehicle, Guid ownerId, CancellationToken cancellationToken)
    {
        var layout = await db.SeatLayouts.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == layoutId && (item.OwnerId == null || item.OwnerId == ownerId), cancellationToken);
        if (layout is null)
        {
            return TripErrors.LayoutNotFound;
        }

        return layout.VehicleType != vehicle.VehicleType || layout.SeatCount > vehicle.SeatCount ? TripErrors.LayoutDoesNotFitVehicle : null;
    }
}
