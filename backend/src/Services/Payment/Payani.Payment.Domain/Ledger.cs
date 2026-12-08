using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

/// <summary>
/// One line in an owner's account: fares earned (+), commission (-), refunds (-), cash already collected (-) and
/// payouts (-). The balance is the sum of amounts; weekly settlement pays the positive balance.
/// </summary>
public sealed class OwnerLedgerEntry : Entity
{
    private OwnerLedgerEntry()
    {
        Currency = Money.Lkr;
        Description = string.Empty;
    }

    public OwnerLedgerEntry(Guid ownerId, LedgerEntryType type, decimal amount, string description, DateTime occurredAtUtc, Guid? bookingId = null, Guid? tripId = null, Guid? paymentId = null, Guid? payoutId = null)
        : base(Guid.NewGuid())
    {
        OwnerId = ownerId;
        EntryType = type;
        Amount = decimal.Round(amount, 2);
        Currency = Money.Lkr;
        Description = description;
        OccurredAt = occurredAtUtc;
        BookingId = bookingId;
        TripId = tripId;
        PaymentId = paymentId;
        PayoutId = payoutId;
    }

    public Guid OwnerId { get; private set; }

    public LedgerEntryType EntryType { get; private set; }

    /// <summary>Positive increases what Payani owes the owner; negative decreases it.</summary>
    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public string Description { get; private set; }

    public DateTime OccurredAt { get; private set; }

    public Guid? BookingId { get; private set; }

    public Guid? TripId { get; private set; }

    public Guid? PaymentId { get; private set; }

    public Guid? PayoutId { get; private set; }

    public void AssignToPayout(Guid payoutId) => PayoutId = payoutId;
}

/// <summary>A weekly settlement to an owner's bank account.</summary>
public sealed class Payout : AggregateRoot
{
    private Payout()
    {
        Currency = Money.Lkr;
    }

    public Payout(Guid ownerId, DateOnly periodStart, DateOnly periodEnd, decimal fares, decimal commission, decimal refunds, decimal cashCollected)
        : base(Guid.NewGuid())
    {
        if (periodEnd < periodStart)
        {
            throw new DomainException("payout.period", "The period end is before its start.");
        }

        OwnerId = ownerId;
        PeriodStart = periodStart;
        PeriodEnd = periodEnd;
        FareAmount = fares;
        CommissionAmount = commission;
        RefundAmount = refunds;
        CashCollectedAmount = cashCollected;
        NetAmount = fares - commission - refunds - cashCollected;
        Currency = Money.Lkr;
        Status = PayoutStatus.Draft;
    }

    public Guid OwnerId { get; private set; }

    public DateOnly PeriodStart { get; private set; }

    public DateOnly PeriodEnd { get; private set; }

    public decimal FareAmount { get; private set; }

    public decimal CommissionAmount { get; private set; }

    public decimal RefundAmount { get; private set; }

    public decimal CashCollectedAmount { get; private set; }

    public decimal NetAmount { get; private set; }

    public string Currency { get; private set; }

    public PayoutStatus Status { get; private set; }

    public Guid? ApprovedBy { get; private set; }

    public DateTime? ApprovedAt { get; private set; }

    public DateTime? PaidAt { get; private set; }

    public string? BankReference { get; private set; }

    public string? Notes { get; private set; }

    public void Approve(Guid financeUserId, DateTime utcNow)
    {
        if (Status != PayoutStatus.Draft)
        {
            throw new DomainException("payout.status", "Only draft payouts can be approved.");
        }

        Status = PayoutStatus.Approved;
        ApprovedBy = financeUserId;
        ApprovedAt = utcNow;
    }

    public void MarkPaid(string bankReference, DateTime utcNow)
    {
        if (Status != PayoutStatus.Approved)
        {
            throw new DomainException("payout.status", "Approve the payout before marking it paid.");
        }

        Status = PayoutStatus.Paid;
        BankReference = bankReference;
        PaidAt = utcNow;
    }

    public void MarkFailed(string notes)
    {
        Status = PayoutStatus.Failed;
        Notes = notes;
    }

    public void Cancel(string notes)
    {
        if (Status == PayoutStatus.Paid)
        {
            throw new DomainException("payout.paid", "A paid payout cannot be cancelled.");
        }

        Status = PayoutStatus.Cancelled;
        Notes = notes;
    }
}
