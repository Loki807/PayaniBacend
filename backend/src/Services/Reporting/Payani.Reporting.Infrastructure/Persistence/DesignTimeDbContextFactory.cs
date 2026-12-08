using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Reporting.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<ReportingDbContext>
{
    protected override string ConnectionName => "reportdb";

    protected override string DatabaseName => "ReportDb";

    protected override ReportingDbContext Create(DbContextOptions<ReportingDbContext> options) => new(options);
}
