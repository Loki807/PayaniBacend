using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

/// <summary>
/// Every PayHere notify call, stored before processing. The idempotency key (order id + payment id + status code)
/// is unique, so a repeated notification is recognised and ignored.
/// </summary>
public sealed class PaymentNotification : Entity
{
    private PaymentNotification()
    {
        Provider = string.Empty;
        OrderId = string.Empty;
        IdempotencyKey = string.Empty;
        Payload = string.Empty;
    }

    public PaymentNotification(string provider, string orderId, string? providerPaymentId, int statusCode, decimal? amount, string? currency, bool signatureValid, string payload, DateTime receivedAtUtc)
        : base(Guid.NewGuid())
    {
        Provider = provider;
        OrderId = orderId;
        ProviderPaymentId = providerPaymentId;
        StatusCode = statusCode;
        Amount = amount;
        Currency = currency;
        SignatureValid = signatureValid;
        Payload = payload;
        ReceivedAt = receivedAtUtc;
        IdempotencyKey = $"{provider}:{orderId}:{providerPaymentId}:{statusCode}";
    }

    public string Provider { get; private set; }

    public string OrderId { get; private set; }

    public string? ProviderPaymentId { get; private set; }

    /// <summary>PayHere status_code: 2 success, 0 pending, -1 cancelled, -2 failed, -3 charged back.</summary>
    public int StatusCode { get; private set; }

    public decimal? Amount { get; private set; }

    public string? Currency { get; private set; }

    public bool SignatureValid { get; private set; }

    /// <summary>The form fields as JSON, with the signature but without card data.</summary>
    public string Payload { get; private set; }

    public string IdempotencyKey { get; private set; }

    public DateTime ReceivedAt { get; private set; }

    public DateTime? ProcessedAt { get; private set; }

    public string? ProcessingError { get; private set; }

    public void MarkProcessed(DateTime utcNow) => ProcessedAt = utcNow;

    public void MarkFailed(string error, DateTime utcNow)
    {
        ProcessingError = error.Length <= 1000 ? error : error[..1000];
        ProcessedAt = utcNow;
    }
}
