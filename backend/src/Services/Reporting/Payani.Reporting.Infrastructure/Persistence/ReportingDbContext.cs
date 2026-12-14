using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Reporting.Application;
using Payani.Reporting.Domain;

namespace Payani.Reporting.Infrastructure.Persistence;

/// <summary>ReportDb: read models fed by integration events, for the admin dashboard and owner statements.</summary>
public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options) : PayaniDbContext(options), IReportingDbContext
{
    public const string SchemaName = "report";

    public DbSet<BookingFact> BookingFacts => Set<BookingFact>();

    public DbSet<DailySalesSummary> DailySales => Set<DailySalesSummary>();

    public DbSet<PendingCommission> PendingCommissions => Set<PendingCommission>();

    public DbSet<ReportRoute> Routes => Set<ReportRoute>();

    protected override string Schema => SchemaName;

    public async Task LockBookingAsync(Guid bookingId, CancellationToken cancellationToken)
    {
        // Consumers run inside the outbox transaction. With READ_COMMITTED_SNAPSHOT each statement after the lock
        // sees what the other handler committed, so the two cannot both miss each other's row.
        if (Database.CurrentTransaction is null)
        {
            return;
        }

        var resource = $"report-booking-{bookingId:N}";
        await Database.ExecuteSqlAsync(
            $"EXEC sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000",
            cancellationToken);
    }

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
            builder.Property(fact => fact.PlatformRevenue).HasPrecision(12, 2);
            builder.Property(fact => fact.RouteName).HasMaxLength(100);
            builder.Property(fact => fact.OperatorName).HasMaxLength(100);
            builder.Ignore(fact => fact.TotalPaid);
            builder.HasIndex(fact => fact.Reference).IsUnique();
            builder.HasIndex(fact => new { fact.BookedDate, fact.OwnerId, fact.TripType });
            builder.HasIndex(fact => new { fact.RouteId, fact.TravelDate });
        });

        modelBuilder.Entity<DailySalesSummary>(builder =>
        {
            builder.ToTable("DailySales");
            foreach (var money in new[] { "GrossFare", "BookingFees", "Discounts", "Commission", "Refunds", "OnlineAmount", "CashAmount", "PlatformRevenue" })
            {
                builder.Property<decimal>(money).HasPrecision(14, 2);
            }

            builder.Property(summary => summary.TripType).HasConversion<byte>();
            builder.Ignore(summary => summary.NetToOwner);
            builder.HasIndex(summary => new { summary.Date, summary.OwnerId, summary.TripType }).IsUnique();
        });

        modelBuilder.Entity<PendingCommission>(builder =>
        {
            builder.ToTable("PendingCommissions");
            builder.HasKey(pending => pending.BookingId);
            builder.Property(pending => pending.BookingId).ValueGeneratedNever();
            builder.Property(pending => pending.Amount).HasPrecision(12, 2);
        });

        modelBuilder.Entity<ReportRoute>(builder =>
        {
            builder.ToTable("Routes");
            builder.HasKey(route => route.RouteId);
            builder.Property(route => route.RouteId).ValueGeneratedNever();
            builder.Property(route => route.FromCity).HasMaxLength(60).IsRequired();
            builder.Property(route => route.ToCity).HasMaxLength(60).IsRequired();
            builder.Ignore(route => route.Name);
        });
    }
}
