using Microsoft.EntityFrameworkCore;
using Payani.Reporting.Domain;

namespace Payani.Reporting.Application;

/// <summary>ReportDb as the application layer sees it.</summary>
public interface IReportingDbContext
{
    DbSet<BookingFact> BookingFacts { get; }

    DbSet<DailySalesSummary> DailySales { get; }

    DbSet<PendingCommission> PendingCommissions { get; }

    DbSet<ReportRoute> Routes { get; }

    /// <summary>
    /// Takes an exclusive lock on one booking's report rows until the current transaction ends, so that
    /// BookingConfirmed and BookingCommissionChanged for the same booking are handled one after the other.
    /// Does nothing outside a transaction.
    /// </summary>
    Task LockBookingAsync(Guid bookingId, CancellationToken cancellationToken);

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
