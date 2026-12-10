using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Fleet;

/// <summary>A trip in the driver app: the list row plus the stops with their times and pickup points.</summary>
public sealed record FleetTripDetail(TripListItem Trip, TripDetail Detail);

/// <summary>
/// The trip day in the driver app. Owners see every trip of their fleet; drivers see the trips they are assigned
/// to and the ones of their owner that have no driver yet. Starting a trip assigns it to the driver who starts it.
/// </summary>
public sealed class FleetTripService(
    ITripDbContext db,
    ICurrentUser currentUser,
    TripListing listing,
    CatalogService catalog,
    IIntegrationEventPublisher events,
    TimeProvider time)
{
    /// <summary>A trip can be started from this long before its departure time.</summary>
    public static readonly TimeSpan StartWindowBefore = TimeSpan.FromHours(2);

    /// <summary>... and until this long after its planned arrival.</summary>
    public static readonly TimeSpan StartWindowAfterArrival = TimeSpan.FromHours(6);

    private Guid OwnerId => currentUser.OwnerId ?? throw new InvalidOperationException("The Fleet policy guarantees an owner_id claim.");

    private bool IsOwner => currentUser.IsInRole(PayaniRoles.Owner);

    /// <summary>Trips on the given Sri Lanka date (today when empty), plus any trip still running from an earlier day.</summary>
    public async Task<IReadOnlyList<TripListItem>> TripsAsync(DateOnly? date, CancellationToken cancellationToken)
    {
        var day = date ?? DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        var ownerId = OwnerId;
        var trips = db.Trips.AsNoTracking().Where(trip => trip.OwnerId == ownerId);
        if (!IsOwner)
        {
            var driverId = currentUser.DriverId;
            trips = trips.Where(trip => trip.DriverId == null || trip.DriverId == driverId);
        }

        var rows = await trips
            .Where(trip => trip.ServiceDate == day || (trip.Status == TripStatus.InProgress && trip.ServiceDate < day))
            .OrderBy(trip => trip.DepartureUtc)
            .Take(100)
            .ToListAsync(cancellationToken);
        var items = new List<TripListItem>(rows.Count);
        foreach (var row in rows)
        {
            items.Add(await listing.TripAsync(row, cancellationToken));
        }

        return items;
    }

    public async Task<Result<FleetTripDetail>> GetAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await FindAsync(tripId, tracking: false, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        var detail = await catalog.GetTripAsync(tripId, currentUser.LanguageCode, includeUnlisted: true, cancellationToken);
        if (detail.IsFailure)
        {
            return detail.Error;
        }

        return new FleetTripDetail(await listing.TripAsync(trip, cancellationToken), detail.Value);
    }

    /// <summary>Starts the trip and publishes TripStarted: seat sales stop and the app starts sharing GPS.</summary>
    public async Task<Result<TripListItem>> StartAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await FindAsync(tripId, tracking: true, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        if (trip.Status is not (TripStatus.Scheduled or TripStatus.Boarding))
        {
            return TripErrors.TripCannotStart;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (now < trip.DepartureUtc - StartWindowBefore)
        {
            return TripErrors.TripTooEarly;
        }

        if (now > trip.ArrivalUtc + StartWindowAfterArrival)
        {
            return TripErrors.TripTooLate;
        }

        if (currentUser.DriverId is { } driverId && !IsOwner)
        {
            trip.AssignDriver(driverId);
        }

        trip.Start();
        await events.PublishAsync(new TripStarted(trip.Id, trip.OwnerId, trip.VehicleId, trip.DriverId, trip.TripType, now), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    /// <summary>Ends a running trip and publishes TripCompleted.</summary>
    public async Task<Result<TripListItem>> CompleteAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await FindAsync(tripId, tracking: true, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        if (trip.Status != TripStatus.InProgress)
        {
            return TripErrors.TripNotRunning;
        }

        trip.Complete();
        await events.PublishAsync(new TripCompleted(trip.Id, trip.OwnerId, trip.DriverId, trip.TripType, time.GetUtcNow().UtcDateTime), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return await listing.TripAsync(trip, cancellationToken);
    }

    private async Task<TripEntity?> FindAsync(Guid tripId, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? db.Trips : db.Trips.AsNoTracking();
        var trip = await query.FirstOrDefaultAsync(candidate => candidate.Id == tripId && candidate.OwnerId == OwnerId, cancellationToken);
        if (trip is null)
        {
            return null;
        }

        // A driver only sees their own trips and unassigned ones of their owner.
        return IsOwner || trip.DriverId is null || trip.DriverId == currentUser.DriverId ? trip : null;
    }
}
