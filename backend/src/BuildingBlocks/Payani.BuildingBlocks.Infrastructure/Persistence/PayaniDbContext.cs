using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace Payani.BuildingBlocks.Infrastructure.Persistence;

/// <summary>
/// Base DbContext for every service database. It includes the MassTransit inbox/outbox tables so that integration
/// events are written in the same transaction as the business data (transactional outbox pattern).
/// </summary>
public abstract class PayaniDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>The SQL schema for this service's tables, for example "identity" or "booking".</summary>
    protected abstract string Schema { get; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.AddInboxStateEntity(builder => builder.ToTable("InboxState", "messaging"));
        modelBuilder.AddOutboxMessageEntity(builder => builder.ToTable("OutboxMessage", "messaging"));
        modelBuilder.AddOutboxStateEntity(builder => builder.ToTable("OutboxState", "messaging"));

        ConfigureModel(modelBuilder);
        modelBuilder.ApplyPayaniConventions();
    }

    /// <summary>Service-specific configuration; usually <c>modelBuilder.ApplyConfigurationsFromAssembly(...)</c>.</summary>
    protected abstract void ConfigureModel(ModelBuilder modelBuilder);
}
