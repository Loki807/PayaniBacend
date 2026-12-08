using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Fleet.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<FleetDbContext>
{
    protected override string ConnectionName => "fleetdb";

    protected override string DatabaseName => "FleetDb";

    protected override FleetDbContext Create(DbContextOptions<FleetDbContext> options) => new(options);
}
