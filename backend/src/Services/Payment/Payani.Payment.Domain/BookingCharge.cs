using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

public enum ChargeStatus
{
    /// <summary>Waiting for the booking to be confirmed (card payment in progress).</summary>
    Open = 1,
    Confirmed = 2,
    Cancelled = 3,
}

/// <summary>
/// Payment Service's copy of a booking (from BookingCreated): what to charge, who earns it and when the seat hold
/// runs out. Its id is the booking id. It also remembers the commission taken, so cancellations reverse the same
/// amounts that were posted.
/// </summary>
public sealed class BookingCharge : AggregateRoot
{
    private BookingCharge()
    {
        Reference = string.Empty;
        Currency = Money.Lkr;
        ContactName = string.Empty;
        ContactPhone = string.Empty;
        LanguageCode = "en";
    }

    public BookingCharge(
        Guid bookingId,
        string reference,
        Guid tripId,
        Guid ownerId,
        Guid payerUserId,
        TripType tripType,
        PaymentMethod paymentMethod,
        int seatCount,
        decimal seatSubtotal,
        decimal bookingFee,
        decimal discountAmount,
        decimal totalAmount,
        string currency,
        DateTime? holdExpiresAtUtc,
        DateTime departureUtc,
        string contactName,
        string contactPhone,
        string? contactEmail,
        string languageCode)
        : base(bookingId)
    {
        Reference = reference;
        TripId = tripId;
        OwnerId = ownerId;
        PayerUserId = payerUserId;
        TripType = tripType;
        PaymentMethod = paymentMethod;
        SeatCount = seatCount;
        SeatSubtotal = decimal.Round(seatSubtotal, 2);
        BookingFee = decimal.Round(bookingFee, 2);
        DiscountAmount = decimal.Round(discountAmount, 2);
        TotalAmount = decimal.Round(totalAmount, 2);
        Currency = currency;
        HoldExpiresAt = holdExpiresAtUtc;
        DepartureUtc = departureUtc;
        ContactName = contactName;
        ContactPhone = contactPhone;
        ContactEmail = contactEmail;
        LanguageCode = languageCode;
        Status = ChargeStatus.Open;
    }

    public Guid BookingId => Id;

    public string Reference { get; private set; }

    public Guid TripId { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid PayerUserId { get; private set; }

    public TripType TripType { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public int SeatCount { get; private set; }

    /// <summary>Fares of all seats before any discount: the operator's earnings before commission.</summary>
    public decimal SeatSubtotal { get; private set; }

    /// <summary>Payani's booking fee (not shared with the operator).</summary>
    public decimal BookingFee { get; private set; }

    /// <summary>Promo discount; Payani pays for it, the operator still earns the full fare.</summary>
    public decimal DiscountAmount { get; private set; }

    public decimal TotalAmount { get; private set; }

    public string Currency { get; private set; }

    public DateTime? HoldExpiresAt { get; private set; }

    public DateTime DepartureUtc { get; private set; }

    public string ContactName { get; private set; }

    public string ContactPhone { get; private set; }

    public string? ContactEmail { get; private set; }

    public string LanguageCode { get; private set; }

    public ChargeStatus Status { get; private set; }

    /// <summary>How many checkouts were started (each one gets its own PayHere order id).</summary>
    public int Attempts { get; private set; }

    /// <summary>The payment that paid this booking.</summary>
    public Guid? PaidByPaymentId { get; private set; }

    public decimal? CommissionPercent { get; private set; }

    public decimal CommissionAmount { get; private set; }

    /// <summary>True once the fare and commission were written to the owner's ledger.</summary>
    public bool PostedToLedger { get; private set; }

    public bool CashCollected { get; private set; }

    public decimal RefundedAmount { get; private set; }

    public DateTime? ConfirmedAt { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public bool IsPaid => PaidByPaymentId is not null;

    /// <summary>Card checkout is possible while the booking waits for payment and its seats are still held.</summary>
    public bool CanCheckout(DateTime utcNow) =>
        Status == ChargeStatus.Open && PaymentMethod == PaymentMethod.PayHere && !IsPaid && TotalAmount > 0 &&
        (HoldExpiresAt is null || HoldExpiresAt > utcNow);

    public int NextAttempt() => ++Attempts;

    /// <summary>Records the paying payment. Returns false when another payment already paid it (a duplicate).</summary>
    public bool MarkPaid(Guid paymentId)
    {
        if (PaidByPaymentId is { } existing)
        {
            return existing == paymentId;
        }

        PaidByPaymentId = paymentId;
        return true;
    }

    /// <summary>
    /// The booking is confirmed: the operator earns the seat fares less commission. Returns the ledger lines to post,
    /// or none when this was already done.
    /// </summary>
    public IReadOnlyList<OwnerLedgerEntry> Confirm(decimal commissionPercent, DateTime utcNow)
    {
        if (Status == ChargeStatus.Cancelled)
        {
            return [];
        }

        Status = ChargeStatus.Confirmed;
        ConfirmedAt ??= utcNow;
        if (PostedToLedger)
        {
            return [];
        }

        CommissionPercent = commissionPercent;
        CommissionAmount = decimal.Round(SeatSubtotal * commissionPercent / 100m, 2, MidpointRounding.AwayFromZero);
        PostedToLedger = true;
        var entries = new List<OwnerLedgerEntry>
        {
            new(OwnerId, LedgerEntryType.Fare, SeatSubtotal, $"Fare {Reference} ({SeatCount} seat{(SeatCount == 1 ? string.Empty : "s")})", utcNow, Id, TripId, PaidByPaymentId),
        };
        if (CommissionAmount > 0)
        {
            entries.Add(new(OwnerId, LedgerEntryType.Commission, -CommissionAmount, $"Commission {commissionPercent:0.##}% {Reference}", utcNow, Id, TripId, PaidByPaymentId));
        }

        return entries;
    }

    /// <summary>
    /// The booking was cancelled with <paramref name="refundAmount"/> going back to the customer. The operator loses
    /// the same share of the fare that the customer gets back, and the commission on that share is returned to them.
    /// A cash booking that nobody travelled on is reversed in full.
    /// </summary>
    public IReadOnlyList<OwnerLedgerEntry> Cancel(decimal refundAmount, DateTime utcNow)
    {
        if (Status == ChargeStatus.Cancelled)
        {
            return [];
        }

        Status = ChargeStatus.Cancelled;
        CancelledAt = utcNow;
        if (!PostedToLedger)
        {
            return [];
        }

        decimal share;
        LedgerEntryType type;
        string label;
        if (PaymentMethod == PaymentMethod.CashToDriver && !CashCollected)
        {
            share = 1m;
            type = LedgerEntryType.Adjustment;
            label = "Cancelled (cash not collected)";
        }
        else
        {
            var farePaid = SeatSubtotal - DiscountAmount;
            share = farePaid <= 0 ? (refundAmount > 0 ? 1m : 0m) : Math.Min(1m, refundAmount / farePaid);
            type = LedgerEntryType.Refund;
            label = $"Refund {share * 100m:0.##}%";
        }

        if (share <= 0)
        {
            return [];
        }

        var fareBack = decimal.Round(SeatSubtotal * share, 2, MidpointRounding.AwayFromZero);
        var commissionBack = decimal.Round(CommissionAmount * share, 2, MidpointRounding.AwayFromZero);
        var entries = new List<OwnerLedgerEntry> { new(OwnerId, type, -fareBack, $"{label} {Reference}", utcNow, Id, TripId, PaidByPaymentId) };
        if (commissionBack > 0)
        {
            entries.Add(new(OwnerId, LedgerEntryType.Commission, commissionBack, $"Commission returned {Reference}", utcNow, Id, TripId, PaidByPaymentId));
        }

        return entries;
    }

    /// <summary>The driver collected the cash, so the operator now holds the whole amount the customer paid.</summary>
    public OwnerLedgerEntry? RecordCashCollected(decimal amount, DateTime utcNow)
    {
        if (PaymentMethod != PaymentMethod.CashToDriver || CashCollected)
        {
            return null;
        }

        CashCollected = true;
        return new OwnerLedgerEntry(OwnerId, LedgerEntryType.CashCollected, -decimal.Round(amount, 2), $"Cash collected {Reference}", utcNow, Id, TripId);
    }

    public void RecordRefund(decimal amount) => RefundedAmount += decimal.Round(amount, 2);
}
