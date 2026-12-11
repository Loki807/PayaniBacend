using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Payani.BuildingBlocks.Infrastructure.Persistence;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Domain;
using PaymentEntity = Payani.Payment.Domain.Payment;

namespace Payani.Payment.Infrastructure.Persistence;

/// <summary>PaymentDb: payments, PayHere notifications, refunds, commission rates, owner ledger, payouts and payment settings.</summary>
public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options) : PayaniDbContext(options), IPaymentDbContext
{
    public const string SchemaName = "payment";

    public DbSet<BookingCharge> Charges => Set<BookingCharge>();

    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();

    public DbSet<PaymentNotification> Notifications => Set<PaymentNotification>();

    public DbSet<Refund> Refunds => Set<Refund>();

    public DbSet<CommissionRate> CommissionRates => Set<CommissionRate>();

    public DbSet<OwnerLedgerEntry> Ledger => Set<OwnerLedgerEntry>();

    public DbSet<Payout> Payouts => Set<Payout>();

    public DbSet<OwnerPayee> Payees => Set<OwnerPayee>();

    public DbSet<PaymentSettings> Settings => Set<PaymentSettings>();

    protected override string Schema => SchemaName;

    protected override void ConfigureModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookingCharge>(ConfigureCharge);
        modelBuilder.Entity<PaymentEntity>(ConfigurePayment);
        modelBuilder.Entity<PaymentNotification>(ConfigureNotification);
        modelBuilder.Entity<Refund>(ConfigureRefund);
        modelBuilder.Entity<CommissionRate>(ConfigureCommission);
        modelBuilder.Entity<OwnerLedgerEntry>(ConfigureLedger);
        modelBuilder.Entity<Payout>(ConfigurePayout);
        modelBuilder.Entity<OwnerPayee>(ConfigurePayee);
        modelBuilder.Entity<PaymentSettings>(ConfigureSettings);
        PaymentSeed.Apply(modelBuilder);
    }

    private static void Money(PropertyBuilder<decimal> property) => property.HasPrecision(12, 2);

    private static void Currency(PropertyBuilder<string> property) => property.HasMaxLength(3).IsUnicode(false).IsFixedLength().IsRequired();

    private static void ConfigureCharge(EntityTypeBuilder<BookingCharge> builder)
    {
        builder.ToTable("BookingCharges");
        builder.Property(charge => charge.Id).ValueGeneratedNever();
        builder.Ignore(charge => charge.BookingId);
        builder.Ignore(charge => charge.IsPaid);
        builder.Property(charge => charge.Reference).HasMaxLength(11).IsUnicode(false).IsRequired();
        builder.HasIndex(charge => charge.Reference).IsUnique();
        builder.Property(charge => charge.TripType).HasConversion<byte>();
        builder.Property(charge => charge.PaymentMethod).HasConversion<byte>();
        builder.Property(charge => charge.Status).HasConversion<byte>();
        Money(builder.Property(charge => charge.SeatSubtotal));
        Money(builder.Property(charge => charge.BookingFee));
        Money(builder.Property(charge => charge.DiscountAmount));
        Money(builder.Property(charge => charge.TotalAmount));
        Money(builder.Property(charge => charge.CommissionAmount));
        Money(builder.Property(charge => charge.RefundedAmount));
        builder.Property(charge => charge.CommissionPercent).HasPrecision(5, 2);
        Currency(builder.Property(charge => charge.Currency));
        builder.Property(charge => charge.ContactName).HasMaxLength(100).IsRequired();
        builder.Property(charge => charge.ContactPhone).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(charge => charge.ContactEmail).HasMaxLength(200).IsUnicode(false);
        builder.Property(charge => charge.LanguageCode).HasMaxLength(2).IsUnicode(false).IsFixedLength().IsRequired();
        builder.HasIndex(charge => new { charge.OwnerId, charge.DepartureUtc });
        builder.HasIndex(charge => charge.PayerUserId);
    }

    private static void ConfigurePayment(EntityTypeBuilder<PaymentEntity> builder)
    {
        builder.ToTable("Payments");
        builder.Property(payment => payment.BookingReference).HasMaxLength(11).IsUnicode(false).IsRequired();
        builder.Property(payment => payment.OrderId).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.HasIndex(payment => payment.OrderId).IsUnique();
        builder.Property(payment => payment.Method).HasConversion<byte>();
        builder.Property(payment => payment.Provider).HasMaxLength(20).IsUnicode(false).IsRequired();
        Money(builder.Property(payment => payment.Amount));
        Money(builder.Property(payment => payment.RefundedAmount));
        Currency(builder.Property(payment => payment.Currency));
        builder.Property(payment => payment.Status).HasConversion<byte>();
        builder.Property(payment => payment.ProviderPaymentId).HasMaxLength(40).IsUnicode(false);
        builder.Property(payment => payment.ProviderMethod).HasMaxLength(20).IsUnicode(false);
        builder.Property(payment => payment.CardMasked).HasMaxLength(20).IsUnicode(false);
        builder.Property(payment => payment.StatusMessage).HasMaxLength(300);
        builder.HasIndex(payment => payment.BookingId);
        builder.HasIndex(payment => new { payment.OwnerId, payment.CompletedAt });
        builder.HasIndex(payment => payment.ProviderPaymentId).HasFilter("[ProviderPaymentId] IS NOT NULL");
    }

    private static void ConfigureNotification(EntityTypeBuilder<PaymentNotification> builder)
    {
        builder.ToTable("PaymentNotifications");
        builder.Property(notification => notification.Provider).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.Property(notification => notification.OrderId).HasMaxLength(20).IsUnicode(false).IsRequired();
        builder.Property(notification => notification.ProviderPaymentId).HasMaxLength(40).IsUnicode(false);
        builder.Property(notification => notification.Amount).HasPrecision(12, 2);
        builder.Property(notification => notification.Currency).HasMaxLength(3).IsUnicode(false).IsFixedLength();
        builder.Property(notification => notification.Payload).HasMaxLength(4000).IsRequired();
        builder.Property(notification => notification.IdempotencyKey).HasMaxLength(100).IsUnicode(false).IsRequired();
        builder.HasIndex(notification => notification.IdempotencyKey).IsUnique();
        builder.Property(notification => notification.ProcessingError).HasMaxLength(1000);
        builder.HasIndex(notification => new { notification.OrderId, notification.ReceivedAt });
    }

    private static void ConfigureRefund(EntityTypeBuilder<Refund> builder)
    {
        builder.ToTable("Refunds");
        Money(builder.Property(refund => refund.Amount));
        Currency(builder.Property(refund => refund.Currency));
        builder.Property(refund => refund.Reason).HasMaxLength(300).IsRequired();
        builder.Property(refund => refund.Status).HasConversion<byte>();
        builder.Property(refund => refund.ProviderRefundId).HasMaxLength(40).IsUnicode(false);
        builder.Property(refund => refund.FailureReason).HasMaxLength(500);
        builder.HasIndex(refund => refund.BookingId);
        builder.HasIndex(refund => refund.Status);
        builder.HasOne<PaymentEntity>().WithMany().HasForeignKey(refund => refund.PaymentId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureCommission(EntityTypeBuilder<CommissionRate> builder)
    {
        builder.ToTable("CommissionRates", table => table.HasCheckConstraint("CK_CommissionRates_Percent", "[Percent] BETWEEN 0 AND 50"));
        builder.Property(rate => rate.Percent).HasPrecision(5, 2);
        builder.Property(rate => rate.TripType).HasConversion<byte?>();
        builder.Property(rate => rate.Notes).HasMaxLength(300);
        builder.Ignore(rate => rate.Specificity);
        builder.HasIndex(rate => new { rate.OwnerId, rate.TripType, rate.EffectiveFrom });
    }

    private static void ConfigureLedger(EntityTypeBuilder<OwnerLedgerEntry> builder)
    {
        builder.ToTable("OwnerLedger");
        builder.Property(entry => entry.EntryType).HasConversion<byte>();
        Money(builder.Property(entry => entry.Amount));
        Currency(builder.Property(entry => entry.Currency));
        builder.Property(entry => entry.Description).HasMaxLength(200).IsRequired();
        builder.HasIndex(entry => new { entry.OwnerId, entry.OccurredAt }).IncludeProperties(entry => new { entry.Amount, entry.EntryType });
        builder.HasIndex(entry => entry.PayoutId).HasFilter("[PayoutId] IS NOT NULL");
        builder.HasIndex(entry => entry.BookingId).HasFilter("[BookingId] IS NOT NULL");
        builder.HasOne<Payout>().WithMany().HasForeignKey(entry => entry.PayoutId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigurePayout(EntityTypeBuilder<Payout> builder)
    {
        builder.ToTable("Payouts");
        Money(builder.Property(payout => payout.FareAmount));
        Money(builder.Property(payout => payout.CommissionAmount));
        Money(builder.Property(payout => payout.RefundAmount));
        Money(builder.Property(payout => payout.CashCollectedAmount));
        Money(builder.Property(payout => payout.NetAmount));
        Currency(builder.Property(payout => payout.Currency));
        builder.Property(payout => payout.Status).HasConversion<byte>();
        builder.Property(payout => payout.BankReference).HasMaxLength(60);
        builder.Property(payout => payout.Notes).HasMaxLength(500);
        builder.HasIndex(payout => new { payout.OwnerId, payout.PeriodStart }).IsUnique().HasFilter("[IsDeleted] = 0 AND [Status] IN (1, 2, 3)");
        builder.HasIndex(payout => payout.Status);
    }

    private static void ConfigurePayee(EntityTypeBuilder<OwnerPayee> builder)
    {
        builder.ToTable("OwnerPayees");
        builder.HasKey(payee => payee.OwnerId);
        builder.Property(payee => payee.OwnerId).ValueGeneratedNever();
        builder.Property(payee => payee.BusinessName).HasMaxLength(150).IsRequired();
        builder.Property(payee => payee.PhoneNumber).HasMaxLength(16).IsUnicode(false).IsRequired();
        builder.Property(payee => payee.BankName).HasMaxLength(100);
        builder.Property(payee => payee.BranchName).HasMaxLength(100);
        builder.Property(payee => payee.AccountName).HasMaxLength(100);
        builder.Property(payee => payee.AccountNumber).HasMaxLength(30).IsUnicode(false);
        builder.Ignore(payee => payee.HasBankAccount);
    }

    private static void ConfigureSettings(EntityTypeBuilder<PaymentSettings> builder)
    {
        builder.ToTable("PaymentSettings", table => table.HasCheckConstraint("CK_PaymentSettings_Singleton", "[Id] = 1"));
        builder.HasKey(settings => settings.Id);
        builder.Property(settings => settings.Id).ValueGeneratedNever();
        Money(builder.Property(settings => settings.CashLimitPerBooking));
        builder.Property(settings => settings.UpdatedBy).HasMaxLength(64);
    }
}
