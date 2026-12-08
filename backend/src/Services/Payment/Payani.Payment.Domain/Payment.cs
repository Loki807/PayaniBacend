using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

/// <summary>
/// One attempt to pay for a booking, by PayHere (card or bank) or cash to the driver. OrderId is what PayHere
/// sends back in its notification, and is unique.
/// </summary>
public sealed class Payment : AggregateRoot
{
    private Payment()
    {
        OrderId = string.Empty;
        BookingReference = string.Empty;
        Currency = Money.Lkr;
        Provider = string.Empty;
    }

    private Payment(Guid id)
        : base(id)
    {
        OrderId = string.Empty;
        BookingReference = string.Empty;
        Currency = Money.Lkr;
        Provider = string.Empty;
    }

    public Guid BookingId { get; private set; }

    public string BookingReference { get; private set; }

    /// <summary>Order id sent to PayHere: the booking reference plus an attempt number, for example PY-7KQ9M2XA-1.</summary>
    public string OrderId { get; private set; }

    public Guid PayerUserId { get; private set; }

    public Guid OwnerId { get; private set; }

    public PaymentMethod Method { get; private set; }

    /// <summary>payhere or cash.</summary>
    public string Provider { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public PaymentStatus Status { get; private set; }

    /// <summary>PayHere payment_id.</summary>
    public string? ProviderPaymentId { get; private set; }

    /// <summary>VISA, MASTER, AMEX, EZCASH, MCASH, GENIE, VISHWA, PAYAPP, HNB, FRIMI or BANK.</summary>
    public string? ProviderMethod { get; private set; }

    /// <summary>Masked card number from PayHere, for example ************4242.</summary>
    public string? CardMasked { get; private set; }

    public string? StatusMessage { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public decimal RefundedAmount { get; private set; }

    public static Payment Start(Guid bookingId, string bookingReference, int attempt, Guid payerUserId, Guid ownerId, PaymentMethod method, decimal amount, string currency = Money.Lkr)
    {
        if (amount <= 0)
        {
            throw new DomainException("payment.amount", "Payment amount must be more than zero.");
        }

        return new Payment(Guid.NewGuid())
        {
            BookingId = bookingId,
            BookingReference = bookingReference,
            OrderId = $"{bookingReference}-{attempt}",
            PayerUserId = payerUserId,
            OwnerId = ownerId,
            Method = method,
            Provider = method == PaymentMethod.PayHere ? "payhere" : "cash",
            Amount = decimal.Round(amount, 2),
            Currency = currency,
            Status = PaymentStatus.Initiated,
        };
    }

    /// <summary>Returns false when the payment was already final (a repeated notification), so the caller does nothing.</summary>
    public bool Succeed(string? providerPaymentId, string? providerMethod, string? cardMasked, decimal amountPaid, DateTime utcNow)
    {
        if (Status == PaymentStatus.Succeeded)
        {
            return false;
        }

        if (Status != PaymentStatus.Initiated)
        {
            throw new DomainException("payment.status", $"A {Status} payment cannot succeed.");
        }

        if (decimal.Round(amountPaid, 2) != Amount)
        {
            throw new DomainException("payment.amount_mismatch", $"Paid {amountPaid:N2} but expected {Amount:N2}.");
        }

        Status = PaymentStatus.Succeeded;
        ProviderPaymentId = providerPaymentId;
        ProviderMethod = providerMethod;
        CardMasked = cardMasked;
        CompletedAt = utcNow;
        return true;
    }

    public bool Fail(PaymentStatus status, string message, DateTime utcNow)
    {
        if (status is not (PaymentStatus.Failed or PaymentStatus.Cancelled or PaymentStatus.ChargedBack))
        {
            throw new ArgumentOutOfRangeException(nameof(status));
        }

        if (Status == status)
        {
            return false;
        }

        if (Status == PaymentStatus.Succeeded && status != PaymentStatus.ChargedBack)
        {
            return false;
        }

        Status = status;
        StatusMessage = message;
        CompletedAt = utcNow;
        return true;
    }

    public void RecordRefund(decimal amount)
    {
        if (Status is not (PaymentStatus.Succeeded or PaymentStatus.PartiallyRefunded))
        {
            throw new DomainException("payment.not_refundable", "Only successful payments can be refunded.");
        }

        if (amount <= 0 || RefundedAmount + amount > Amount)
        {
            throw new DomainException("payment.refund_too_much", "The refund is more than what was paid.");
        }

        RefundedAmount += amount;
        Status = RefundedAmount == Amount ? PaymentStatus.Refunded : PaymentStatus.PartiallyRefunded;
    }
}
