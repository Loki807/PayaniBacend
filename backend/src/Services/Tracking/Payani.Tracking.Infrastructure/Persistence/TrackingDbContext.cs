using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Tracking.Application;
using Payani.Tracking.Domain;

namespace Payani.Tracking.Infrastructure.Persistence;

/// <summary>TrackingDb: live trip status and the GPS history of each trip.</summary>
public sealed class TrackingDbContext(DbContextOptions<TrackingDbContext> options) : PayaniDbContext(options), ITrackingDbContext
{
    public const string SchemaName = "tracking";

    public DbSet<TripTracking> Trips => Set<TripTracking>();

    public DbSet<LocationPoint> LocationPoints => Set<LocationPoint>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TripTracking>(builder =>
        {
            builder.ToTable("TripTracking");
            builder.Property(trip => trip.Status).HasConversion<byte>();
            builder.Property(trip => trip.LastLatitude).HasPrecision(9, 6);
            builder.Property(trip => trip.LastLongitude).HasPrecision(9, 6);
            builder.Property(trip => trip.LastSpeedKmh).HasPrecision(5, 1);
            builder.Property(trip => trip.LastHeading).HasPrecision(5, 1);
            builder.HasIndex(trip => trip.TripId).IsUnique();
            builder.HasIndex(trip => new { trip.DriverId, trip.Status });
            builder.HasIndex(trip => new { trip.Status, trip.ScheduledDepartureUtc });
        });

        modelBuilder.Entity<LocationPoint>(builder =>
        {
            builder.ToTable("LocationPoints");
            builder.HasKey(point => point.Id);
            builder.Property(point => point.Id).UseIdentityColumn();
            builder.Property(point => point.Latitude).HasPrecision(9, 6);
            builder.Property(point => point.Longitude).HasPrecision(9, 6);
            builder.Property(point => point.SpeedKmh).HasPrecision(5, 1);
            builder.Property(point => point.Heading).HasPrecision(5, 1);
            builder.Property(point => point.AccuracyMeters).HasPrecision(7, 1);
            builder.HasIndex(point => new { point.TripId, point.RecordedAt });
            builder.HasIndex(point => point.ReceivedAt);
        });
    }
}
