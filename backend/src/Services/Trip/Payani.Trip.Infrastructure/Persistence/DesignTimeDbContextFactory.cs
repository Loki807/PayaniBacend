using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Trip.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<TripDbContext>
{
    protected override string ConnectionName => "tripdb";

    protected override string DatabaseName => "TripDb";

    protected override TripDbContext Create(DbContextOptions<TripDbContext> options) => new(options);
}
