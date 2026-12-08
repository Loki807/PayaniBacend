using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

/// <summary>Money returned to a customer for a cancelled booking (through PayHere's refund API).</summary>
public sealed class Refund : AggregateRoot
{
    private Refund()
    {
        Currency = Money.Lkr;
        Reason = string.Empty;
    }

    public Refund(Guid paymentId, Guid bookingId, decimal amount, string currency, string reason, Guid? requestedBy)
        : base(Guid.NewGuid())
    {
        if (amount <= 0)
        {
            throw new DomainException("refund.amount", "Refund must be more than zero.");
        }

        PaymentId = paymentId;
        BookingId = bookingId;
        Amount = decimal.Round(amount, 2);
        Currency = currency;
        Reason = reason;
        RequestedBy = requestedBy;
        Status = RefundStatus.Requested;
    }

    public Guid PaymentId { get; private set; }

    public Guid BookingId { get; private set; }

    public decimal Amount { get; private set; }

    public string Currency { get; private set; }

    public string Reason { get; private set; }

    public Guid? RequestedBy { get; private set; }

    public RefundStatus Status { get; private set; }

    public string? ProviderRefundId { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public string? FailureReason { get; private set; }

    public int Attempts { get; private set; }

    public void StartProcessing()
    {
        Status = RefundStatus.Processing;
        Attempts++;
    }

    public void Succeed(string providerRefundId, DateTime utcNow)
    {
        Status = RefundStatus.Succeeded;
        ProviderRefundId = providerRefundId;
        ProcessedAt = utcNow;
        FailureReason = null;
    }

    public void Fail(string reason, DateTime utcNow)
    {
        Status = RefundStatus.Failed;
        FailureReason = reason;
        ProcessedAt = utcNow;
    }
}
