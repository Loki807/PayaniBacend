using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Trip.Application.Abstractions;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Scheduling;

/// <summary>
/// Creates trips from active schedules for the coming days, applying the matching pricing rule. Trips that already
/// exist for a schedule and date are skipped, so it is safe to run every night (Hangfire runs it; the database
/// migrator runs it for demo data). Schedules of a suspended operator or vehicle are skipped.
/// </summary>
public sealed class TripGenerator(ITripDbContext db)
{
    public const int MaxDays = 120;

    public Task<IReadOnlyList<TripEntity>> GenerateAsync(DateOnly fromDate, int days, CancellationToken cancellationToken) =>
        GenerateAsync(fromDate, days, scheduleId: null, beforeSave: null, cancellationToken);

    /// <param name="fromDate">First service date (Sri Lanka calendar).</param>
    /// <param name="days">Number of days to generate, 1 to <see cref="MaxDays"/>.</param>
    /// <param name="scheduleId">Only this schedule, or every active schedule when null.</param>
    /// <param name="beforeSave">Runs before the trips are saved, in the same unit of work (used to publish TripCreated through the outbox).</param>
    /// <param name="cancellationToken">Cancels the database work.</param>
    public async Task<IReadOnlyList<TripEntity>> GenerateAsync(
        DateOnly fromDate,
        int days,
        Guid? scheduleId,
        Func<IReadOnlyList<TripEntity>, CancellationToken, Task>? beforeSave,
        CancellationToken cancellationToken)
    {
        if (days is < 1 or > MaxDays)
        {
            throw new ArgumentOutOfRangeException(nameof(days), $"Generate between 1 and {MaxDays} days.");
        }

        var toDate = fromDate.AddDays(days - 1);
        var activeOperators = db.Operators.Where(item => item.IsActive).Select(item => item.OwnerId);
        var activeVehicles = db.FleetVehicles.Where(item => item.IsActive).Select(item => item.VehicleId);
        var schedules = await db.Schedules
            .Where(schedule => schedule.IsActive && (scheduleId == null || schedule.Id == scheduleId))
            .Where(schedule => activeOperators.Contains(schedule.OwnerId) && activeVehicles.Contains(schedule.VehicleId))
            .ToListAsync(cancellationToken);
        if (schedules.Count == 0)
        {
            return [];
        }

        var layoutIds = schedules.Select(schedule => schedule.SeatLayoutId).Distinct().ToList();
        var layouts = await db.SeatLayouts.AsNoTracking()
            .Where(layout => layoutIds.Contains(layout.Id))
            .ToDictionaryAsync(layout => layout.Id, cancellationToken);
        var rules = await db.PricingRules.AsNoTracking()
            .Where(rule => rule.IsActive && rule.ValidFrom <= toDate && rule.ValidTo >= fromDate)
            .OrderByDescending(rule => rule.Priority)
            .ToListAsync(cancellationToken);
        var scheduleIds = schedules.Select(schedule => schedule.Id).ToList();
        var existing = await db.Trips.IgnoreQueryFilters()
            .Where(trip => trip.ScheduleId != null && scheduleIds.Contains(trip.ScheduleId.Value) && trip.ServiceDate >= fromDate && trip.ServiceDate <= toDate)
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

        if (created.Count == 0)
        {
            return [];
        }

        db.Trips.AddRange(created);
        if (beforeSave is not null)
        {
            await beforeSave(created, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return created;
    }
}

/// <summary>Display names for trip types.</summary>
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
