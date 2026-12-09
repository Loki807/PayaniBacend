using Microsoft.EntityFrameworkCore;
using Payani.Booking.Domain;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Scheduling;
using Payani.Trip.Infrastructure.Persistence;

namespace Payani.DbMigrator;

/// <summary>
/// Creates trips from the seeded schedules and the matching seat inventory in BookingDb. In the running system the
/// Booking service builds its inventory from the TripCreated event; the migrator writes it directly so a fresh
/// database is searchable and bookable at once. Safe to run again: existing trips and inventory are skipped.
/// </summary>
internal sealed class DemoTripSeeder(TripDbContext tripDb, BookingDbContext bookingDb, TimeProvider timeProvider)
{
    public async Task<(int Trips, int Inventory)> SeedAsync(int days, CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(timeProvider.GetUtcNow().UtcDateTime));
        var created = await new TripGenerator(tripDb).GenerateAsync(today, days, cancellationToken);

        var lastDay = today.AddDays(days - 1);
        var trips = await tripDb.Trips.AsNoTracking()
            .Where(trip => trip.ServiceDate >= today && trip.ServiceDate <= lastDay)
            .ToListAsync(cancellationToken);
        var tripIds = trips.Select(trip => trip.Id).ToList();
        var known = (await bookingDb.TripInventory.AsNoTracking()
            .Where(inventory => tripIds.Contains(inventory.Id))
            .Select(inventory => inventory.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var routes = await tripDb.Routes.AsNoTracking().ToDictionaryAsync(route => route.Id, cancellationToken);
        var stops = await tripDb.Stops.AsNoTracking().ToDictionaryAsync(stop => stop.Id, stop => stop.NameEn, cancellationToken);

        var added = 0;
        foreach (var trip in trips.Where(trip => !known.Contains(trip.Id)))
        {
            var route = routes[trip.RouteId];
            bookingDb.TripInventory.Add(new TripInventory(
                trip.Id,
                trip.OwnerId,
                trip.RouteId,
                trip.TripType,
                stops[route.FromStopId],
                stops[route.ToStopId],
                trip.DepartureUtc,
                trip.TotalSeats,
                trip.SeatPrice,
                trip.Currency));
            added++;
        }

        await bookingDb.SaveChangesAsync(cancellationToken);
        return (created.Count, added);
    }
}
