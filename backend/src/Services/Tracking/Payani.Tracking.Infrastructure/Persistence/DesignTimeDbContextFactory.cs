using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Tracking.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<TrackingDbContext>
{
    protected override string ConnectionName => "trackingdb";

    protected override string DatabaseName => "TrackingDb";

    protected override TrackingDbContext Create(DbContextOptions<TrackingDbContext> options) => new(options);
}
