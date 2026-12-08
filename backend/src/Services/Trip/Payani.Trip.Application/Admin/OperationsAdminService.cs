using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Owners;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Admin;

/// <summary>Admin view of day-to-day operations: operators, schedules, trips, cancellations and transfer rates.</summary>
public sealed class OperationsAdminService(
    ITripDbContext db,
    TripListing listing,
    TripCommands commands,
    CatalogService catalog,
    TimeProvider time,
    IValidator<ReasonRequest> reasonValidator)
{
    public async Task<TripAdminSummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        var weekEnd = today.AddDays(6);
        var week = db.Trips.Where(trip => trip.ServiceDate >= today && trip.ServiceDate <= weekEnd);
        return new TripAdminSummary(
            await db.Routes.CountAsync(route => route.IsActive, cancellationToken),
            await db.Stops.CountAsync(stop => stop.IsActive, cancellationToken),
            await db.Schedules.CountAsync(schedule => schedule.IsActive, cancellationToken),
            await db.Operators.CountAsync(item => item.IsActive, cancellationToken),
            await db.Trips.CountAsync(trip => trip.ServiceDate == today && trip.Status != TripStatus.Cancelled, cancellationToken),
            await week.CountAsync(trip => trip.Status != TripStatus.Cancelled, cancellationToken),
            await week.CountAsync(trip => trip.Status == TripStatus.Cancelled, cancellationToken),
            await week.CountAsync(trip => trip.Status == TripStatus.Scheduled && trip.DriverId == null, cancellationToken));
    }

    public async Task<IReadOnlyList<OperatorResponse>> ListOperatorsAsync(bool? isActive, CancellationToken cancellationToken)
    {
        var query = db.Operators.AsNoTracking();
        if (isActive is { } active)
        {
            query = query.Where(item => item.IsActive == active);
        }

        return await query
            .OrderBy(item => item.BusinessName)
            .Select(item => new OperatorResponse(
                item.OwnerId,
                item.BusinessName,
                item.IsActive,
                item.UpdatedAt,
                db.FleetVehicles.Count(vehicle => vehicle.OwnerId == item.OwnerId && vehicle.IsActive),
                db.FleetDrivers.Count(driver => driver.OwnerId == item.OwnerId),
                db.Schedules.Count(schedule => schedule.OwnerId == item.OwnerId && schedule.IsActive)))
            .ToListAsync(cancellationToken);
    }

    public Task<PagedResult<ScheduleResponse>> ListSchedulesAsync(ScheduleListQuery query, CancellationToken cancellationToken) =>
        listing.SchedulesAsync(query, cancellationToken);

    public async Task<Result<ScheduleResponse>> DeactivateScheduleAsync(Guid scheduleId, CancellationToken cancellationToken)
    {
        var schedule = await db.Schedules.FirstOrDefaultAsync(item => item.Id == scheduleId, cancellationToken);
        if (schedule is null)
        {
            return TripErrors.ScheduleNotFound;
        }

        schedule.Deactivate();
        await db.SaveChangesAsync(cancellationToken);
        return await listing.ScheduleAsync(schedule, cancellationToken);
    }

    public Task<PagedResult<TripListItem>> ListTripsAsync(TripListQuery query, CancellationToken cancellationToken) =>
        listing.TripsAsync(query, cancellationToken);

    public Task<Result<TripDetail>> GetTripAsync(Guid tripId, CancellationToken cancellationToken) =>
        catalog.GetTripAsync(tripId, "en", includeUnlisted: true, cancellationToken);

    public async Task<Result<TripListItem>> CancelTripAsync(Guid tripId, ReasonRequest request, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var trip = await db.Trips.FirstOrDefaultAsync(item => item.Id == tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        await commands.CancelAsync(trip, request.Reason, cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    public async Task<IReadOnlyList<TransferRateResponse>> ListTransferRatesAsync(Guid? airportStopId, Guid? ownerId, CancellationToken cancellationToken)
    {
        var query = db.TransferRates.AsNoTracking();
        if (airportStopId is { } airport)
        {
            query = query.Where(rate => rate.AirportStopId == airport);
        }

        if (ownerId is { } owner)
        {
            query = query.Where(rate => rate.OwnerId == owner);
        }

        var rates = await query.OrderBy(rate => rate.AirportStopId).ThenBy(rate => rate.Price).ToListAsync(cancellationToken);
        return await commands.ToResponsesAsync(rates, cancellationToken);
    }

    public async Task<Result<TransferRateResponse>> SetTransferActiveAsync(Guid rateId, bool isActive, CancellationToken cancellationToken)
    {
        var rate = await db.TransferRates.FirstOrDefaultAsync(item => item.Id == rateId, cancellationToken);
        if (rate is null)
        {
            return TripErrors.TransferRateNotFound;
        }

        if (isActive)
        {
            rate.Activate();
        }
        else
        {
            rate.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);
        return (await commands.ToResponsesAsync([rate], cancellationToken))[0];
    }
}
