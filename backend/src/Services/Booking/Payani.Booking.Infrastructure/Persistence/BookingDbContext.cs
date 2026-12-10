using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.Booking.Application.Abstractions;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Booking.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Booking.Infrastructure.Persistence;

/// <summary>
/// BookingDb: trip inventory (local copy), bookings, passengers, booked seats, QR tickets, private/airport hire
/// requests and quotes, reviews, promo codes and support tickets.
/// </summary>
public sealed class BookingDbContext(DbContextOptions<BookingDbContext> options) : PayaniDbContext(options), IBookingDbContext
{
    public const string SchemaName = "booking";

    public DbSet<TripInventory> TripInventory => Set<TripInventory>();

    public DbSet<BookingEntity> Bookings => Set<BookingEntity>();

    public DbSet<BookingPassenger> Passengers => Set<BookingPassenger>();

    public DbSet<BookedSeat> BookedSeats => Set<BookedSeat>();

    public DbSet<Ticket> Tickets => Set<Ticket>();

    public DbSet<HireRequest> HireRequests => Set<HireRequest>();

    public DbSet<HireQuote> HireQuotes => Set<HireQuote>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();

    public DbSet<PromoRedemption> PromoRedemptions => Set<PromoRedemption>();

    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();

    public DbSet<BookingSettings> Settings => Set<BookingSettings>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TripInventory>(ConfigureInventory);
        modelBuilder.Entity<BookingEntity>(ConfigureBooking);
        modelBuilder.Entity<BookingPassenger>(ConfigurePassenger);
        modelBuilder.Entity<BookedSeat>(ConfigureSeat);
        modelBuilder.Entity<Ticket>(ConfigureTicket);
        modelBuilder.Entity<HireRequest>(ConfigureHireRequest);
        modelBuilder.Entity<HireQuote>(ConfigureHireQuote);
        modelBuilder.Entity<Review>(ConfigureReview);
        modelBuilder.Entity<PromoCode>(ConfigurePromo);
        modelBuilder.Entity<PromoRedemption>(ConfigureRedemption);
        modelBuilder.Entity<SupportTicket>(ConfigureSupport);
        modelBuilder.Entity<BookingSettings>(ConfigureSettings);
        BookingSeed.Apply(modelBuilder);
    }

    private static void Money(PropertyBuilder<decimal> property) => property.HasPrecision(12, 2);

    private static void Currency(PropertyBuilder<string> property) => property.HasMaxLength(3).IsUnicode(false).IsFixedLength().IsRequired();

    private static void ConfigureInventory(EntityTypeBuilder<TripInventory> builder)
    {
        builder.ToTable("TripInventory", table => table.HasCheckConstraint("CK_TripInventory_Seats", "[BookedSeats] >= 0 AND [BookedSeats] <= [TotalSeats]"));
        builder.Property(trip => trip.TripType).HasConversion<byte>();
        builder.Property(trip => trip.Status).HasConversion<byte>();
        builder.Property(trip => trip.FromCity).HasMaxLength(60).IsRequired();
        builder.Property(trip => trip.ToCity).HasMaxLength(60).IsRequired();
        Money(builder.Property(trip => trip.SeatPrice));
        Currency(builder.Property(trip => trip.Currency));
        builder.Ignore(trip => trip.TripId);
        builder.Ignore(trip => trip.AvailableSeats);
        builder.HasIndex(trip => new { trip.OwnerId, trip.DepartureUtc });
    }

    private static void ConfigureBooking(EntityTypeBuilder<BookingEntity> builder)
    {
        builder.ToTable("Bookings");
        builder.Property(booking => booking.Reference).HasMaxLength(11).IsUnicode(false).IsRequired();
        builder.HasIndex(booking => booking.Reference).IsUnique();
        builder.Property(booking => booking.TripType).HasConversion<byte>();
        builder.Property(booking => booking.Status).HasConversion<byte>();
        builder.Property(booking => booking.PaymentMethod).HasConversion<byte>();
        builder.Property(booking => booking.PaymentState).HasConversion<byte>();
        Money(builder.Property(booking => booking.SeatSubtotal));
        Money(builder.Property(booking => booking.BookingFee));
        Money(builder.Property(booking => booking.DiscountAmount));
        Money(builder.Property(booking => booking.TotalAmount));
        Money(builder.Property(booking => booking.RefundAmount));
        Currency(builder.Property(booking => booking.Currency));
        builder.Property(booking => booking.PromoCode).HasMaxLength(30).IsUnicode(false);
        builder.Property(booking => booking.PickupAddress).HasMaxLength(300);
        builder.Property(booking => booking.FlightNumber).HasMaxLength(10).IsUnicode(false);
        builder.Property(booking => booking.ContactName).HasMaxLength(100).IsRequired();
        builder.Property(booking => booking.ContactPhone).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(booking => booking.ContactEmail).HasMaxLength(200).IsUnicode(false);
        builder.Property(booking => booking.LanguageCode).HasMaxLength(2).IsUnicode(false).IsRequired();
        builder.Property(booking => booking.CancellationReason).HasMaxLength(300);
        builder.Property(booking => booking.FromStopName).HasMaxLength(60);
        builder.Property(booking => booking.ToStopName).HasMaxLength(60);
        builder.Property(booking => booking.RouteName).HasMaxLength(100);
        builder.Property(booking => booking.OperatorName).HasMaxLength(100);
        builder.Property(booking => booking.PickupPointName).HasMaxLength(100);
        builder.Property(booking => booking.DropPointName).HasMaxLength(100);
        builder.Property(booking => booking.RefundTerms).HasMaxLength(200).IsUnicode(false).IsRequired();

        builder.HasIndex(booking => new { booking.PayerUserId, booking.CreatedAt });
        builder.HasIndex(booking => new { booking.TripId, booking.Status });
        builder.HasIndex(booking => new { booking.OwnerId, booking.DepartureUtc });
        builder.HasIndex(booking => booking.HoldExpiresAt).HasFilter("[Status] = 1");
        builder.HasIndex(booking => booking.HireRequestId).HasFilter("[HireRequestId] IS NOT NULL");

        builder.HasMany(booking => booking.Passengers).WithOne().HasForeignKey(passenger => passenger.BookingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(booking => booking.Passengers).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasMany(booking => booking.Seats).WithOne().HasForeignKey(seat => seat.BookingId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(booking => booking.Seats).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigurePassenger(EntityTypeBuilder<BookingPassenger> builder)
    {
        builder.ToTable("BookingPassengers");
        builder.Property(passenger => passenger.FullName).HasMaxLength(100).IsRequired();
        builder.Property(passenger => passenger.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(passenger => passenger.Gender).HasConversion<byte>();
        builder.Property(passenger => passenger.IdentityNumber).HasMaxLength(20).IsUnicode(false);
        builder.Property(passenger => passenger.SeatNumber).HasMaxLength(10).IsUnicode(false);
        builder.Property(passenger => passenger.Status).HasConversion<byte>();
        builder.HasIndex(passenger => passenger.BookingId);
        builder.HasIndex(passenger => passenger.PhoneNumber);
    }

    private static void ConfigureSeat(EntityTypeBuilder<BookedSeat> builder)
    {
        builder.ToTable("BookedSeats");
        builder.HasKey(seat => seat.Id);
        builder.Property(seat => seat.SeatNumber).HasMaxLength(10).IsUnicode(false).IsRequired();

        // The rule that makes double booking impossible: one active row per seat per trip.
        builder.HasIndex(seat => new { seat.TripId, seat.SeatNumber })
            .IsUnique()
            .HasFilter("[IsActive] = 1")
            .HasDatabaseName("UX_BookedSeats_Trip_Seat_Active");
        builder.HasIndex(seat => seat.BookingId);
    }

    private static void ConfigureTicket(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets");
        builder.Property(ticket => ticket.Code).HasMaxLength(24).IsUnicode(false).IsFixedLength().IsRequired();
        builder.HasIndex(ticket => ticket.Code).IsUnique();
        builder.HasIndex(ticket => ticket.PassengerId).IsUnique();
        builder.HasIndex(ticket => new { ticket.TripId, ticket.ScannedAt });
        builder.Ignore(ticket => ticket.QrPayload);
        builder.HasOne<BookingEntity>().WithMany().HasForeignKey(ticket => ticket.BookingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<BookingPassenger>().WithMany().HasForeignKey(ticket => ticket.PassengerId).OnDelete(DeleteBehavior.NoAction);
    }

    private static void ConfigureHireRequest(EntityTypeBuilder<HireRequest> builder)
    {
        builder.ToTable("HireRequests");
        builder.Property(request => request.TripType).HasConversion<byte>();
        builder.Property(request => request.Direction).HasConversion<byte>();
        builder.Property(request => request.VehicleType).HasConversion<byte>();
        builder.Property(request => request.Status).HasConversion<byte>();
        builder.Property(request => request.PickupAddress).HasMaxLength(300).IsRequired();
        builder.Property(request => request.DropAddress).HasMaxLength(300).IsRequired();
        builder.Property(request => request.PickupLatitude).HasPrecision(9, 6);
        builder.Property(request => request.PickupLongitude).HasPrecision(9, 6);
        builder.Property(request => request.FlightNumber).HasMaxLength(10).IsUnicode(false);
        builder.Property(request => request.ContactName).HasMaxLength(100).IsRequired();
        builder.Property(request => request.ContactPhone).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(request => request.Notes).HasMaxLength(500);
        builder.HasIndex(request => new { request.Status, request.PickupAtUtc });
        builder.HasIndex(request => request.CustomerUserId);
        builder.HasMany(request => request.Quotes).WithOne().HasForeignKey(quote => quote.HireRequestId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(request => request.Quotes).UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    private static void ConfigureHireQuote(EntityTypeBuilder<HireQuote> builder)
    {
        builder.ToTable("HireQuotes");
        Money(builder.Property(quote => quote.Price));
        Currency(builder.Property(quote => quote.Currency));
        builder.Property(quote => quote.Message).HasMaxLength(500);
        builder.Property(quote => quote.OperatorName).HasMaxLength(100).IsRequired();
        builder.Property(quote => quote.VehicleDescription).HasMaxLength(100);
        builder.Property(quote => quote.Status).HasConversion<byte>();
        builder.HasIndex(quote => new { quote.OwnerId, quote.Status });
    }

    private static void ConfigureReview(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews", table => table.HasCheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5"));
        builder.Property(review => review.Comment).HasMaxLength(1000);
        builder.Property(review => review.OwnerReply).HasMaxLength(1000);
        builder.Property(review => review.Status).HasConversion<byte>();
        builder.HasIndex(review => review.BookingId).IsUnique();
        builder.HasIndex(review => new { review.OwnerId, review.Status });
    }

    private static void ConfigurePromo(EntityTypeBuilder<PromoCode> builder)
    {
        builder.ToTable("PromoCodes");
        builder.Property(promo => promo.Code).HasMaxLength(30).IsUnicode(false).IsRequired();
        builder.HasIndex(promo => promo.Code).IsUnique().HasFilter("[IsDeleted] = 0");
        builder.Property(promo => promo.Description).HasMaxLength(200).IsRequired();
        builder.Property(promo => promo.DiscountType).HasConversion<byte>();
        builder.Property(promo => promo.TripType).HasConversion<byte?>();
        builder.Property(promo => promo.Value).HasPrecision(12, 2);
        builder.Property(promo => promo.MaxDiscount).HasPrecision(12, 2);
        builder.Property(promo => promo.MinOrderAmount).HasPrecision(12, 2);
    }

    private static void ConfigureRedemption(EntityTypeBuilder<PromoRedemption> builder)
    {
        builder.ToTable("PromoRedemptions");
        Money(builder.Property(redemption => redemption.DiscountAmount));
        builder.HasIndex(redemption => new { redemption.PromoCodeId, redemption.UserId });
        builder.HasIndex(redemption => redemption.BookingId).IsUnique();
        builder.HasOne<PromoCode>().WithMany().HasForeignKey(redemption => redemption.PromoCodeId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureSupport(EntityTypeBuilder<SupportTicket> builder)
    {
        builder.ToTable("SupportTickets");
        builder.Property(ticket => ticket.Reference).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(ticket => ticket.Reference).IsUnique();
        builder.Property(ticket => ticket.Category).HasConversion<byte>();
        builder.Property(ticket => ticket.Priority).HasConversion<byte>();
        builder.Property(ticket => ticket.Status).HasConversion<byte>();
        builder.Property(ticket => ticket.Subject).HasMaxLength(150).IsRequired();
        builder.Property(ticket => ticket.Message).HasMaxLength(4000).IsRequired();
        builder.Property(ticket => ticket.Resolution).HasMaxLength(2000);
        builder.HasIndex(ticket => new { ticket.Status, ticket.Priority });
        builder.HasIndex(ticket => ticket.UserId);
        builder.HasIndex(ticket => ticket.BookingId).HasFilter("[BookingId] IS NOT NULL");
    }

    private static void ConfigureSettings(EntityTypeBuilder<BookingSettings> builder)
    {
        builder.ToTable("Settings", table => table.HasCheckConstraint("CK_Settings_Singleton", "[Id] = 1"));
        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        Money(builder.Property(settings => settings.CashLimitPerBooking));
    }
}
