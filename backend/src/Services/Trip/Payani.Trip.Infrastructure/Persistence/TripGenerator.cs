using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Infrastructure.Persistence;

/// <summary>
/// Creates trips from active schedules for the coming days, applying the matching pricing rule. Trips that already
/// exist for a schedule and date are skipped, so it is safe to run every night (Phase 3 schedules it with Hangfire;
/// the database migrator runs it for demo data).
/// </summary>
public sealed class TripGenerator(TripDbContext db)
{
    public async Task<IReadOnlyList<TripEntity>> GenerateAsync(DateOnly fromDate, int days, CancellationToken cancellationToken)
    {
        if (days is < 1 or > 120)
        {
            throw new ArgumentOutOfRangeException(nameof(days), "Generate between 1 and 120 days.");
        }

        var toDate = fromDate.AddDays(days - 1);
        var schedules = await db.Schedules.Where(schedule => schedule.IsActive).ToListAsync(cancellationToken);
        var layouts = await db.SeatLayouts.AsNoTracking().ToDictionaryAsync(layout => layout.Id, cancellationToken);
        var rules = await db.PricingRules.AsNoTracking()
            .Where(rule => rule.IsActive && rule.ValidFrom <= toDate && rule.ValidTo >= fromDate)
            .OrderByDescending(rule => rule.Priority)
            .ToListAsync(cancellationToken);
        var existing = await db.Trips.IgnoreQueryFilters()
            .Where(trip => trip.ScheduleId != null && trip.ServiceDate >= fromDate && trip.ServiceDate <= toDate)
            .Select(trip => new { trip.ScheduleId, trip.ServiceDate })
            .ToListAsync(cancellationToken);
        var existingKeys = existing.Select(trip => (trip.ScheduleId!.Value, trip.ServiceDate)).ToHashSet();

        var created = new List<TripEntity>();
        for (var date = fromDate; date <= toDate; date = date.AddDays(1))
        {
            foreach (var schedule in schedules.Where(schedule => schedule.RunsOn(date) && !existingKeys.Contains((schedule.Id, date))))
            {
                var layout = layouts[schedule.SeatLayoutId];
                var trip = schedule.CreateTrip(date, layout.SeatCount, layout.VehicleType);
                var rule = rules.FirstOrDefault(candidate => candidate.Matches(schedule.RouteId, schedule.TripType, date));
                if (rule is not null)
                {
                    trip.ChangePrice(rule.Apply(schedule.SeatPrice));
                }

                created.Add(trip);
            }
        }

        db.Trips.AddRange(created);
        await db.SaveChangesAsync(cancellationToken);
        return created;
    }
}

/// <summary>Maps a trip to the fields other services need (sent in TripCreated).</summary>
public static class TripTypeNames
{
    public static string Describe(TripType type) => type switch
    {
        TripType.Bus => "Bus",
        TripType.SharedVan => "Shared van",
        TripType.PrivateHire => "Private hire",
        _ => "Airport transfer",
    };
}
