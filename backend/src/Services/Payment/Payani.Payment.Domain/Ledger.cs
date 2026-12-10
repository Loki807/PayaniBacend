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

    /// <summary>The payout was cancelled or failed: the line is open again for the next settlement.</summary>
    public void ReleaseFromPayout() => PayoutId = null;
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

    /// <summary>The bank returned the transfer. The ledger lines go back to the owner's open balance.</summary>
    public void MarkFailed(string notes)
    {
        if (Status != PayoutStatus.Approved)
        {
            throw new DomainException("payout.status", "Only an approved payout can fail.");
        }

        Status = PayoutStatus.Failed;
        Notes = notes;
    }

    /// <summary>The ledger line that records the money sent, posted when the payout is marked paid.</summary>
    public OwnerLedgerEntry ToLedgerEntry(DateTime utcNow) =>
        new(OwnerId, LedgerEntryType.Payout, -NetAmount, $"Payout {PeriodStart:yyyy-MM-dd} to {PeriodEnd:yyyy-MM-dd} ({BankReference})", utcNow, payoutId: Id);

    /// <summary>Whether the payout still holds its ledger lines (draft, approved or paid).</summary>
    public bool HoldsEntries => Status is PayoutStatus.Draft or PayoutStatus.Approved or PayoutStatus.Paid;

    /// <summary>
    /// Totals a set of unsettled ledger lines the way a payout shows them: fares (with adjustments), and commission,
    /// refunds and cash collected as positive deductions. Net is the plain sum of the lines.
    /// </summary>
    public static Payout FromEntries(Guid ownerId, DateOnly periodStart, DateOnly periodEnd, IReadOnlyCollection<OwnerLedgerEntry> entries)
    {
        decimal Sum(params LedgerEntryType[] types) => entries.Where(entry => types.Contains(entry.EntryType)).Sum(entry => entry.Amount);
        return new Payout(
            ownerId,
            periodStart,
            periodEnd,
            Sum(LedgerEntryType.Fare, LedgerEntryType.Adjustment),
            -Sum(LedgerEntryType.Commission),
            -Sum(LedgerEntryType.Refund),
            -Sum(LedgerEntryType.CashCollected));
    }

    public void Cancel(string notes)
    {
        if (Status is not (PayoutStatus.Draft or PayoutStatus.Approved))
        {
            throw new DomainException("payout.status", "Only a draft or approved payout can be cancelled.");
        }

        Status = PayoutStatus.Cancelled;
        Notes = notes;
    }
}

/// <summary>
/// Where an owner's payouts go: a copy of the business name, phone and bank account kept by Fleet Service, received
/// through <c>OwnerPayeeUpdated</c>. Payment Service never reads FleetDb.
/// </summary>
public sealed class OwnerPayee
{
    private OwnerPayee()
    {
    }

    public OwnerPayee(Guid ownerId) => OwnerId = ownerId;

    public Guid OwnerId { get; private set; }

    public string BusinessName { get; private set; } = string.Empty;

    public string PhoneNumber { get; private set; } = string.Empty;

    public string? BankName { get; private set; }

    public string? BranchName { get; private set; }

    public string? AccountName { get; private set; }

    public string? AccountNumber { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public bool HasBankAccount => !string.IsNullOrWhiteSpace(AccountNumber);

    public void Update(string businessName, string phoneNumber, string? bankName, string? branchName, string? accountName, string? accountNumber, DateTime utcNow)
    {
        BusinessName = businessName;
        PhoneNumber = phoneNumber;
        BankName = bankName;
        BranchName = branchName;
        AccountName = accountName;
        AccountNumber = accountNumber;
        UpdatedAt = utcNow;
    }
}
