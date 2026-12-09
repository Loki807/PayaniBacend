using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Infrastructure.Persistence;

/// <summary>
/// TripDb: stops, pickup points, routes, seat layouts, schedules, trips and fares, pricing rules, booking fees,
/// airport transfer rates and cancellation policies, plus read-only copies of approved operators, vehicles and
/// drivers that Fleet Service sends as events.
/// </summary>
public sealed class TripDbContext(DbContextOptions<TripDbContext> options) : PayaniDbContext(options), ITripDbContext
{
    public const string SchemaName = "trip";

    public DbSet<Stop> Stops => Set<Stop>();

    public DbSet<PickupPoint> PickupPoints => Set<PickupPoint>();

    public DbSet<Route> Routes => Set<Route>();

    public DbSet<RouteStop> RouteStops => Set<RouteStop>();

    public DbSet<SeatLayout> SeatLayouts => Set<SeatLayout>();

    public DbSet<Schedule> Schedules => Set<Schedule>();

    public DbSet<TripEntity> Trips => Set<TripEntity>();

    public DbSet<PricingRule> PricingRules => Set<PricingRule>();

    public DbSet<BookingFeeRule> BookingFeeRules => Set<BookingFeeRule>();

    public DbSet<TransferRate> TransferRates => Set<TransferRate>();

    public DbSet<CancellationPolicy> CancellationPolicies => Set<CancellationPolicy>();

    public DbSet<Operator> Operators => Set<Operator>();

    public DbSet<FleetVehicle> FleetVehicles => Set<FleetVehicle>();

    public DbSet<FleetDriver> FleetDrivers => Set<FleetDriver>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Stop>(ConfigureStop);
        modelBuilder.Entity<PickupPoint>(ConfigurePickupPoint);
        modelBuilder.Entity<Route>(ConfigureRoute);
        modelBuilder.Entity<RouteStop>(ConfigureRouteStop);
        modelBuilder.Entity<SeatLayout>(ConfigureLayout);
        modelBuilder.Entity<LayoutSeat>(ConfigureLayoutSeat);
        modelBuilder.Entity<Schedule>(ConfigureSchedule);
        modelBuilder.Entity<TripEntity>(ConfigureTrip);
        modelBuilder.Entity<TripFare>(ConfigureFare);
        modelBuilder.Entity<PricingRule>(ConfigurePricingRule);
        modelBuilder.Entity<BookingFeeRule>(ConfigureBookingFee);
        modelBuilder.Entity<TransferRate>(ConfigureTransferRate);
        modelBuilder.Entity<CancellationPolicy>(ConfigurePolicy);
        modelBuilder.Entity<CancellationPolicyRule>(ConfigurePolicyRule);
        modelBuilder.Entity<Operator>(ConfigureOperator);
        modelBuilder.Entity<FleetVehicle>(ConfigureFleetVehicle);
        modelBuilder.Entity<FleetDriver>(ConfigureFleetDriver);
        TripSeed.Apply(modelBuilder);
    }

    private static void Money(PropertyBuilder<decimal> property) => property.HasPrecision(12, 2);

    private static void ConfigureName<T>(EntityTypeBuilder<T> builder)
        where T : class
    {
        builder.Property<string>("NameEn").HasMaxLength(120).IsRequired();
        builder.Property<string>("NameTa").HasMaxLength(120).IsRequired();
        builder.Property<string>("NameSi").HasMaxLength(120).IsRequired();
        builder.Ignore("Name");
    }

    private static void ConfigureStop(EntityTypeBuilder<Stop> builder)
    {
        builder.ToTable("Stops");
        builder.Property(stop => stop.Code).HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.HasIndex(stop => stop.Code).IsUnique();
        ConfigureName(builder);
        builder.Property(stop => stop.District).HasMaxLength(60).IsRequired();
        builder.Property(stop => stop.StopType).HasConversion<byte>();
        builder.Property(stop => stop.Latitude).HasPrecision(9, 6);
        builder.Property(stop => stop.Longitude).HasPrecision(9, 6);
        builder.Property(stop => stop.AirportCode).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        builder.HasMany(stop => stop.PickupPoints).WithOne().HasForeignKey(point => point.StopId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(stop => stop.PickupPoints).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurePickupPoint(EntityTypeBuilder<PickupPoint> builder)
    {
        builder.ToTable("PickupPoints");
        ConfigureName(builder);
        builder.Property(point => point.Landmark).HasMaxLength(200);
        builder.Property(point => point.Latitude).HasPrecision(9, 6);
        builder.Property(point => point.Longitude).HasPrecision(9, 6);
        builder.HasIndex(point => new { point.StopId, point.SortOrder });
    }

    private static void ConfigureRoute(EntityTypeBuilder<Route> builder)
    {
        builder.ToTable("Routes");
        builder.Property(route => route.Code).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(route => route.Code).IsUnique();
        builder.Property(route => route.Slug).HasMaxLength(80).IsUnicode(false).IsRequired();
        builder.HasIndex(route => route.Slug).IsUnique();
        builder.Property(route => route.Name).HasMaxLength(120).IsRequired();
        builder.Property(route => route.DistanceKm).HasPrecision(7, 1);
        builder.HasIndex(route => new { route.FromStopId, route.ToStopId });
        builder.HasOne<Stop>().WithMany().HasForeignKey(route => route.FromStopId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Stop>().WithMany().HasForeignKey(route => route.ToStopId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(route => route.Stops).WithOne().HasForeignKey(stop => stop.RouteId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(route => route.Stops).HasField("_stops").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureRouteStop(EntityTypeBuilder<RouteStop> builder)
    {
        builder.ToTable("RouteStops");
        builder.HasKey(stop => new { stop.RouteId, stop.Sequence });
        builder.HasIndex(stop => new { stop.RouteId, stop.StopId }).IsUnique();
        builder.Property(stop => stop.DistanceFromStartKm).HasPrecision(7, 1);
        builder.HasOne<Stop>().WithMany().HasForeignKey(stop => stop.StopId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureLayout(EntityTypeBuilder<SeatLayout> builder)
    {
        builder.ToTable("SeatLayouts");
        builder.Property(layout => layout.Name).HasMaxLength(80).IsRequired();
        builder.Property(layout => layout.VehicleType).HasConversion<byte>();
        builder.HasIndex(layout => layout.OwnerId);
        builder.HasMany(layout => layout.Seats).WithOne().HasForeignKey(seat => seat.LayoutId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(layout => layout.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureLayoutSeat(EntityTypeBuilder<LayoutSeat> builder)
    {
        builder.ToTable("LayoutSeats");
        builder.HasKey(seat => new { seat.LayoutId, seat.Deck, seat.Row, seat.Column });
        builder.Property(seat => seat.SeatNumber).HasMaxLength(10).IsUnicode(false).IsRequired();
        builder.Property(seat => seat.SeatType).HasConversion<byte>();
        builder.HasIndex(seat => new { seat.LayoutId, seat.SeatNumber }).IsUnique().HasFilter("[IsBookable] = 1");
    }

    private static void ConfigureSchedule(EntityTypeBuilder<Schedule> builder)
    {
        builder.ToTable("Schedules");
        builder.Property(schedule => schedule.TripType).HasConversion<byte>();
        builder.Property(schedule => schedule.Days).HasConversion<byte>();
        Money(builder.Property(schedule => schedule.SeatPrice));
        builder.HasIndex(schedule => new { schedule.OwnerId, schedule.IsActive });
        builder.HasIndex(schedule => schedule.RouteId);
        builder.HasOne<Route>().WithMany().HasForeignKey(schedule => schedule.RouteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SeatLayout>().WithMany().HasForeignKey(schedule => schedule.SeatLayoutId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureTrip(EntityTypeBuilder<TripEntity> builder)
    {
        builder.ToTable("Trips");
        builder.Property(trip => trip.TripType).HasConversion<byte>();
        builder.Property(trip => trip.VehicleType).HasConversion<byte>();
        builder.Property(trip => trip.Status).HasConversion<byte>();
        Money(builder.Property(trip => trip.SeatPrice));
        builder.Property(trip => trip.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        builder.Property(trip => trip.CancellationReason).HasMaxLength(300);
        builder.Property(trip => trip.Notes).HasMaxLength(500);

        // Search: trips on a route on a date that are open for booking.
        builder.HasIndex(trip => new { trip.RouteId, trip.ServiceDate, trip.Status }).IncludeProperties(trip => new { trip.DepartureUtc, trip.SeatPrice, trip.TripType });
        builder.HasIndex(trip => new { trip.OwnerId, trip.DepartureUtc });
        builder.HasIndex(trip => new { trip.DriverId, trip.DepartureUtc }).HasFilter("[DriverId] IS NOT NULL");
        builder.HasIndex(trip => new { trip.ScheduleId, trip.ServiceDate }).IsUnique().HasFilter("[ScheduleId] IS NOT NULL AND [IsDeleted] = 0");

        builder.HasOne<Route>().WithMany().HasForeignKey(trip => trip.RouteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Schedule>().WithMany().HasForeignKey(trip => trip.ScheduleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SeatLayout>().WithMany().HasForeignKey(trip => trip.SeatLayoutId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(trip => trip.Fares).WithOne().HasForeignKey(fare => fare.TripId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(trip => trip.Fares).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureFare(EntityTypeBuilder<TripFare> builder)
    {
        builder.ToTable("TripFares");
        builder.HasKey(fare => new { fare.TripId, fare.FromStopId, fare.ToStopId });
        Money(builder.Property(fare => fare.Price));
        builder.HasOne<Stop>().WithMany().HasForeignKey(fare => fare.FromStopId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Stop>().WithMany().HasForeignKey(fare => fare.ToStopId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePricingRule(EntityTypeBuilder<PricingRule> builder)
    {
        builder.ToTable("PricingRules");
        builder.Property(rule => rule.Name).HasMaxLength(100).IsRequired();
        builder.Property(rule => rule.TripType).HasConversion<byte?>();
        builder.Property(rule => rule.Days).HasConversion<byte>();
        builder.Property(rule => rule.AdjustmentType).HasConversion<byte>();
        builder.Property(rule => rule.Value).HasPrecision(12, 2);
        builder.HasIndex(rule => new { rule.IsActive, rule.ValidFrom, rule.ValidTo });
    }

    private static void ConfigureBookingFee(EntityTypeBuilder<BookingFeeRule> builder)
    {
        builder.ToTable("BookingFeeRules");
        builder.Property(rule => rule.TripType).HasConversion<byte?>();
        Money(builder.Property(rule => rule.FeePerSeat));
        builder.HasIndex(rule => new { rule.TripType, rule.EffectiveFrom }).IsUnique().HasFilter("[IsDeleted] = 0");
    }

    private static void ConfigureTransferRate(EntityTypeBuilder<TransferRate> builder)
    {
        builder.ToTable("TransferRates");
        builder.Property(rate => rate.Destination).HasMaxLength(120).IsRequired();
        builder.Property(rate => rate.VehicleType).HasConversion<byte>();
        Money(builder.Property(rate => rate.Price));
        builder.HasIndex(rate => new { rate.AirportStopId, rate.IsActive });
        builder.HasIndex(rate => rate.OwnerId);
        builder.HasOne<Stop>().WithMany().HasForeignKey(rate => rate.AirportStopId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Stop>().WithMany().HasForeignKey(rate => rate.DestinationStopId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePolicy(EntityTypeBuilder<CancellationPolicy> builder)
    {
        builder.ToTable("CancellationPolicies");
        builder.Property(policy => policy.Name).HasMaxLength(100).IsRequired();
        builder.Property(policy => policy.TripType).HasConversion<byte?>();
        builder.HasMany(policy => policy.Rules).WithOne().HasForeignKey(rule => rule.PolicyId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(policy => policy.Rules).HasField("_rules").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurePolicyRule(EntityTypeBuilder<CancellationPolicyRule> builder)
    {
        builder.ToTable("CancellationPolicyRules", table => table.HasCheckConstraint("CK_CancellationPolicyRules_Percent", "[RefundPercent] BETWEEN 0 AND 100"));
        builder.HasKey(rule => new { rule.PolicyId, rule.MinHoursBeforeDeparture });
        builder.Property(rule => rule.RefundPercent).HasPrecision(5, 2);
    }

    private static void ConfigureOperator(EntityTypeBuilder<Operator> builder)
    {
        builder.ToTable("Operators");
        builder.HasKey(item => item.OwnerId);
        builder.Property(item => item.OwnerId).ValueGeneratedNever();
        builder.Property(item => item.BusinessName).HasMaxLength(150).IsRequired();
    }

    private static void ConfigureFleetVehicle(EntityTypeBuilder<FleetVehicle> builder)
    {
        builder.ToTable("FleetVehicles");
        builder.HasKey(item => item.VehicleId);
        builder.Property(item => item.VehicleId).ValueGeneratedNever();
        builder.Property(item => item.RegistrationNumber).HasMaxLength(20).IsRequired();
        builder.Property(item => item.VehicleType).HasConversion<byte>();
        builder.HasIndex(item => item.OwnerId);
    }

    private static void ConfigureFleetDriver(EntityTypeBuilder<FleetDriver> builder)
    {
        builder.ToTable("FleetDrivers");
        builder.HasKey(item => item.DriverId);
        builder.Property(item => item.DriverId).ValueGeneratedNever();
        builder.Property(item => item.FullName).HasMaxLength(120).IsRequired();
        builder.Property(item => item.PhoneNumber).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(item => item.OwnerId);
    }
}
