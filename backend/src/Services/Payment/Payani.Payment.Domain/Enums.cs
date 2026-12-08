namespace Payani.Payment.Domain;

public enum PaymentStatus
{
    Initiated = 1,
    Succeeded = 2,
    Failed = 3,
    Cancelled = 4,
    ChargedBack = 5,
    PartiallyRefunded = 6,
    Refunded = 7,
}

public enum RefundStatus
{
    Requested = 1,
    Processing = 2,
    Succeeded = 3,
    Failed = 4,
}

public enum LedgerEntryType
{
    /// <summary>Fare earned by the owner (credit).</summary>
    Fare = 1,
    /// <summary>Payani's commission (debit).</summary>
    Commission = 2,
    /// <summary>Refund to a customer charged to the owner (debit).</summary>
    Refund = 3,
    /// <summary>Cash the driver collected; the owner already holds it (debit).</summary>
    CashCollected = 4,
    /// <summary>Money sent to the owner's bank (debit).</summary>
    Payout = 5,
    Adjustment = 6,
}

public enum PayoutStatus
{
    Draft = 1,
    Approved = 2,
    Paid = 3,
    Failed = 4,
    Cancelled = 5,
}
