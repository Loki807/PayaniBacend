using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.Identity.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : PayaniDesignTimeDbContextFactory<IdentityDbContext>
{
    protected override string ConnectionName => "identitydb";

    protected override string DatabaseName => "IdentityDb";

    protected override IdentityDbContext Create(DbContextOptions<IdentityDbContext> options) => new(options);
}
