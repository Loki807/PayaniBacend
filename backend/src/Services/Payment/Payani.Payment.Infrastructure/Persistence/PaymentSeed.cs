using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Payment.Domain;

namespace Payani.Payment.Infrastructure.Persistence;

/// <summary>Platform default commission of 10%, and both PayHere and cash payments switched on.</summary>
internal static class PaymentSeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CommissionRate>().HasData(new
        {
            Id = Guid.Parse("50000000-0000-4000-8000-000000000001"),
            Percent = 10m,
            EffectiveFrom = new DateOnly(2026, 12, 1),
            Notes = "Platform default",
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });

        // The demo owner from FleetSeed, so the weekly payout has bank details before any OwnerPayeeUpdated arrives.
        modelBuilder.Entity<OwnerPayee>().HasData(new
        {
            OwnerId = DemoData.Fleet.Owner,
            BusinessName = "Yarl Express",
            PhoneNumber = DemoData.Phones.Owner,
            BankName = "Bank of Ceylon",
            BranchName = "Jaffna",
            AccountName = "Yarl Express (Pvt) Ltd",
            AccountNumber = "0000123456",
            UpdatedAt = SeededAt,
        });

        modelBuilder.Entity<PaymentSettings>().HasData(new
        {
            Id = PaymentSettings.SingletonId,
            CashEnabled = true,
            PayHereEnabled = true,
            CashLimitPerBooking = 25000m,
            UpdatedAt = SeededAt,
            UpdatedBy = "seed",
        });
    }
}
