using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Reporting.Domain;

namespace Payani.Reporting.Infrastructure.Persistence;

/// <summary>ReportDb: read models fed by integration events, for the admin dashboard and owner statements.</summary>
public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options) : PayaniDbContext(options)
{
    public const string SchemaName = "report";

    public DbSet<BookingFact> BookingFacts => Set<BookingFact>();

    public DbSet<DailySalesSummary> DailySales => Set<DailySalesSummary>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookingFact>(builder =>
        {
            builder.ToTable("BookingFacts");
            builder.Property(fact => fact.Id).ValueGeneratedNever();
            builder.Property(fact => fact.Reference).HasMaxLength(11).IsUnicode(false).IsRequired();
            builder.Property(fact => fact.TripType).HasConversion<byte>();
            builder.Property(fact => fact.PaymentMethod).HasConversion<byte>();
            builder.Property(fact => fact.FareAmount).HasPrecision(12, 2);
            builder.Property(fact => fact.BookingFee).HasPrecision(12, 2);
            builder.Property(fact => fact.Discount).HasPrecision(12, 2);
            builder.Property(fact => fact.Commission).HasPrecision(12, 2);
            builder.Property(fact => fact.RefundAmount).HasPrecision(12, 2);
            builder.Ignore(fact => fact.TotalPaid);
            builder.HasIndex(fact => fact.Reference).IsUnique();
            builder.HasIndex(fact => new { fact.BookedDate, fact.OwnerId, fact.TripType });
            builder.HasIndex(fact => new { fact.RouteId, fact.TravelDate });
        });

        modelBuilder.Entity<DailySalesSummary>(builder =>
        {
            builder.ToTable("DailySales");
            foreach (var money in new[] { "GrossFare", "BookingFees", "Discounts", "Commission", "Refunds", "OnlineAmount", "CashAmount" })
            {
                builder.Property<decimal>(money).HasPrecision(14, 2);
            }

            builder.Property(summary => summary.TripType).HasConversion<byte>();
            builder.Ignore(summary => summary.NetToOwner);
            builder.HasIndex(summary => new { summary.Date, summary.OwnerId, summary.TripType }).IsUnique();
        });
    }
}
