using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Reporting.Domain;

namespace Payani.Reporting.Application.Reports;

/// <summary>Keeps the per-day totals in step with the booking facts.</summary>
public sealed class DailySalesBuilder(IReportingDbContext db, TimeProvider time)
{
    /// <summary>Recalculates one (day, owner, trip type) row from its facts.</summary>
    public async Task RecalculateAsync(DateOnly date, Guid ownerId, TripType tripType, CancellationToken cancellationToken)
    {
        var facts = await db.BookingFacts.AsNoTracking()
            .Where(fact => fact.BookedDate == date && fact.OwnerId == ownerId && fact.TripType == tripType)
            .ToListAsync(cancellationToken);
        var row = await db.DailySales.FirstOrDefaultAsync(summary => summary.Date == date && summary.OwnerId == ownerId && summary.TripType == tripType, cancellationToken);
        if (row is null)
        {
            if (facts.Count == 0)
            {
                return;
            }

            row = new DailySalesSummary(date, ownerId, tripType);
            db.DailySales.Add(row);
        }

        row.Recalculate(facts, time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Rebuilds every row for the given days (default: the last 7 Sri Lanka days, run nightly in case an event was
    /// handled while the database was busy). Returns the number of rows written.
    /// </summary>
    public async Task<int> RebuildAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        var keys = await db.BookingFacts.AsNoTracking()
            .Where(fact => fact.BookedDate >= from && fact.BookedDate <= to)
            .Select(fact => new { fact.BookedDate, fact.OwnerId, fact.TripType })
            .Distinct()
            .ToListAsync(cancellationToken);
        var stale = await db.DailySales
            .Where(summary => summary.Date >= from && summary.Date <= to)
            .ToListAsync(cancellationToken);
        foreach (var row in stale.Where(row => !keys.Any(key => key.BookedDate == row.Date && key.OwnerId == row.OwnerId && key.TripType == row.TripType)))
        {
            db.DailySales.Remove(row);
        }

        await db.SaveChangesAsync(cancellationToken);
        foreach (var key in keys)
        {
            await RecalculateAsync(key.BookedDate, key.OwnerId, key.TripType, cancellationToken);
        }

        return keys.Count;
    }

    public Task<int> RebuildRecentAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        return RebuildAsync(today.AddDays(-6), today, cancellationToken);
    }
}
