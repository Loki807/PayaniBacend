using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Listing;

/// <summary>Schedule and trip lists with names filled in; shared by the owner and admin screens.</summary>
public sealed class TripListing(ITripDbContext db)
{
    public async Task<PagedResult<ScheduleResponse>> SchedulesAsync(ScheduleListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var schedules = db.Schedules.AsNoTracking();
        if (query.OwnerId is { } ownerId)
        {
            schedules = schedules.Where(schedule => schedule.OwnerId == ownerId);
        }

        if (query.RouteId is { } routeId)
        {
            schedules = schedules.Where(schedule => schedule.RouteId == routeId);
        }

        if (query.IsActive is { } isActive)
        {
            schedules = schedules.Where(schedule => schedule.IsActive == isActive);
        }

        var total = await schedules.CountAsync(cancellationToken);
        var items = await schedules
            .OrderByDescending(schedule => schedule.IsActive).ThenBy(schedule => schedule.RouteId).ThenBy(schedule => schedule.DepartureTimeLocal)
            .Skip(page.Skip).Take(page.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<ScheduleResponse>(await ToResponsesAsync(items, cancellationToken), page.Page, page.PageSize, total);
    }

    public async Task<ScheduleResponse> ScheduleAsync(Schedule schedule, CancellationToken cancellationToken) =>
        (await ToResponsesAsync([schedule], cancellationToken))[0];

    public async Task<PagedResult<TripListItem>> TripsAsync(TripListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var trips = db.Trips.AsNoTracking();
        if (query.OwnerId is { } ownerId)
        {
            trips = trips.Where(trip => trip.OwnerId == ownerId);
        }

        if (query.RouteId is { } routeId)
        {
            trips = trips.Where(trip => trip.RouteId == routeId);
        }

        if (query.ScheduleId is { } scheduleId)
        {
            trips = trips.Where(trip => trip.ScheduleId == scheduleId);
        }

        if (query.Status is { } status)
        {
            trips = trips.Where(trip => trip.Status == status);
        }

        if (query.FromDate is { } fromDate)
        {
            trips = trips.Where(trip => trip.ServiceDate >= fromDate);
        }

        if (query.ToDate is { } toDate)
        {
            trips = trips.Where(trip => trip.ServiceDate <= toDate);
        }

        var total = await trips.CountAsync(cancellationToken);
        var items = await trips.OrderBy(trip => trip.DepartureUtc).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<TripListItem>(await ToItemsAsync(items, cancellationToken), page.Page, page.PageSize, total);
    }

    public async Task<TripListItem> TripAsync(Domain.Trip trip, CancellationToken cancellationToken) =>
        (await ToItemsAsync([trip], cancellationToken))[0];

    private async Task<IReadOnlyList<ScheduleResponse>> ToResponsesAsync(IReadOnlyList<Schedule> schedules, CancellationToken cancellationToken)
    {
        var routeIds = schedules.Select(schedule => schedule.RouteId).Distinct().ToList();
        var layoutIds = schedules.Select(schedule => schedule.SeatLayoutId).Distinct().ToList();
        var vehicleIds = schedules.Select(schedule => schedule.VehicleId).Distinct().ToList();
        var driverIds = schedules.Where(schedule => schedule.DefaultDriverId != null).Select(schedule => schedule.DefaultDriverId!.Value).Distinct().ToList();
        var ownerIds = schedules.Select(schedule => schedule.OwnerId).Distinct().ToList();

        var routes = await db.Routes.AsNoTracking().IgnoreQueryFilters().Where(route => routeIds.Contains(route.Id)).ToDictionaryAsync(route => route.Id, route => route.Name, cancellationToken);
        var layouts = await db.SeatLayouts.AsNoTracking().IgnoreQueryFilters().Where(layout => layoutIds.Contains(layout.Id)).ToDictionaryAsync(layout => layout.Id, layout => layout.Name, cancellationToken);
        var vehicles = await db.FleetVehicles.AsNoTracking().Where(vehicle => vehicleIds.Contains(vehicle.VehicleId)).ToDictionaryAsync(vehicle => vehicle.VehicleId, vehicle => vehicle.RegistrationNumber, cancellationToken);
        var drivers = await db.FleetDrivers.AsNoTracking().Where(driver => driverIds.Contains(driver.DriverId)).ToDictionaryAsync(driver => driver.DriverId, driver => driver.FullName, cancellationToken);
        var operators = await db.Operators.AsNoTracking().Where(item => ownerIds.Contains(item.OwnerId)).ToDictionaryAsync(item => item.OwnerId, item => item.BusinessName, cancellationToken);

        return schedules.Select(schedule => new ScheduleResponse(
                schedule.Id,
                schedule.OwnerId,
                operators.GetValueOrDefault(schedule.OwnerId, string.Empty),
                schedule.RouteId,
                routes.GetValueOrDefault(schedule.RouteId, string.Empty),
                schedule.VehicleId,
                vehicles.GetValueOrDefault(schedule.VehicleId),
                schedule.SeatLayoutId,
                layouts.GetValueOrDefault(schedule.SeatLayoutId, string.Empty),
                schedule.TripType,
                schedule.DepartureTimeLocal,
                schedule.DurationMinutes,
                schedule.Days,
                schedule.ValidFrom,
                schedule.ValidTo,
                schedule.SeatPrice,
                schedule.HasAirConditioning,
                schedule.DefaultDriverId,
                schedule.DefaultDriverId is { } driverId ? drivers.GetValueOrDefault(driverId) : null,
                schedule.IsActive))
            .ToList();
    }

    private async Task<IReadOnlyList<TripListItem>> ToItemsAsync(IReadOnlyList<Domain.Trip> trips, CancellationToken cancellationToken)
    {
        var routeIds = trips.Select(trip => trip.RouteId).Distinct().ToList();
        var vehicleIds = trips.Select(trip => trip.VehicleId).Distinct().ToList();
        var driverIds = trips.Where(trip => trip.DriverId != null).Select(trip => trip.DriverId!.Value).Distinct().ToList();
        var ownerIds = trips.Select(trip => trip.OwnerId).Distinct().ToList();

        var routes = await db.Routes.AsNoTracking().IgnoreQueryFilters().Where(route => routeIds.Contains(route.Id)).ToDictionaryAsync(route => route.Id, route => route.Name, cancellationToken);
        var vehicles = await db.FleetVehicles.AsNoTracking().Where(vehicle => vehicleIds.Contains(vehicle.VehicleId)).ToDictionaryAsync(vehicle => vehicle.VehicleId, vehicle => vehicle.RegistrationNumber, cancellationToken);
        var drivers = await db.FleetDrivers.AsNoTracking().Where(driver => driverIds.Contains(driver.DriverId)).ToDictionaryAsync(driver => driver.DriverId, driver => driver.FullName, cancellationToken);
        var operators = await db.Operators.AsNoTracking().Where(item => ownerIds.Contains(item.OwnerId)).ToDictionaryAsync(item => item.OwnerId, item => item.BusinessName, cancellationToken);

        return trips.Select(trip => new TripListItem(
                trip.Id,
                trip.OwnerId,
                operators.GetValueOrDefault(trip.OwnerId, string.Empty),
                trip.RouteId,
                routes.GetValueOrDefault(trip.RouteId, string.Empty),
                trip.ScheduleId,
                trip.TripType,
                trip.ServiceDate,
                trip.DepartureUtc,
                SriLankaTime.ToLocalOffset(trip.DepartureUtc),
                trip.ArrivalUtc,
                trip.VehicleId,
                vehicles.GetValueOrDefault(trip.VehicleId),
                trip.DriverId,
                trip.DriverId is { } driverId ? drivers.GetValueOrDefault(driverId) : null,
                trip.SeatPrice,
                trip.TotalSeats,
                trip.HasAirConditioning,
                trip.Status,
                trip.CancellationReason))
            .ToList();
    }
}
