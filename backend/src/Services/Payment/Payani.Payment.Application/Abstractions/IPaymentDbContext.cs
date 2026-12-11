using Microsoft.EntityFrameworkCore;
using Payani.Payment.Domain;
using PaymentEntity = Payani.Payment.Domain.Payment;

namespace Payani.Payment.Application.Abstractions;

/// <summary>PaymentDb as the application layer sees it.</summary>
public interface IPaymentDbContext
{
    DbSet<BookingCharge> Charges { get; }

    DbSet<PaymentEntity> Payments { get; }

    DbSet<PaymentNotification> Notifications { get; }

    DbSet<Refund> Refunds { get; }

    DbSet<CommissionRate> CommissionRates { get; }

    DbSet<OwnerLedgerEntry> Ledger { get; }

    DbSet<Payout> Payouts { get; }

    DbSet<OwnerPayee> Payees { get; }

    DbSet<PaymentSettings> Settings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
