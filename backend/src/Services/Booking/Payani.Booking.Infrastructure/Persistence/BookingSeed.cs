using Microsoft.EntityFrameworkCore;
using Payani.Booking.Domain;

namespace Payani.Booking.Infrastructure.Persistence;

/// <summary>
/// Seeds the WELCOME10 promo code (10% off, up to LKR 500, once per customer, during 2027) and the payment settings
/// copy (same defaults as Payment Service: PayHere and cash on, cash up to LKR 25,000).
/// </summary>
internal static class BookingSeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookingSettings>().HasData(new
        {
            Id = BookingSettings.SingletonId,
            CashEnabled = true,
            PayHereEnabled = true,
            CashLimitPerBooking = 25000m,
            UpdatedAt = SeededAt,
        });

        modelBuilder.Entity<PromoCode>().HasData(new
        {
            Id = Guid.Parse("40000000-0000-4000-8000-000000000001"),
            Code = "WELCOME10",
            Description = "10% off your first Payani booking (up to LKR 500)",
            DiscountType = DiscountType.Percent,
            Value = 10m,
            MaxDiscount = (decimal?)500m,
            ValidFrom = SeededAt,
            ValidTo = new DateTime(2027, 12, 31, 18, 29, 59, DateTimeKind.Utc),
            PerUserLimit = 1,
            UsedCount = 0,
            IsActive = true,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });
    }
}
