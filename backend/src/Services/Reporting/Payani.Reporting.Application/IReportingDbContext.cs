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

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
