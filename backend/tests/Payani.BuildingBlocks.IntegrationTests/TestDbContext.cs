using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Domain;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.BuildingBlocks.IntegrationTests;

internal sealed class TestDbContext(DbContextOptions<TestDbContext> options) : PayaniDbContext(options)
{
    public DbSet<TestRoute> Routes => Set<TestRoute>();

    protected override string Schema => "test";

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<TestRoute>(route =>
        {
            route.HasKey(entity => entity.Id);
            route.Property(entity => entity.Name).HasMaxLength(100);
        });
}

internal sealed class TestRoute : AggregateRoot
{
    public TestRoute(Guid id, string name)
        : base(id)
    {
        Name = name;
    }

    public string Name { get; private set; }

    public DateTime DepartureUtc { get; set; }

    public void Rename(string name) => Name = name;
}
