namespace Payani.Payment.Application.Abstractions;

/// <summary>PayHere's Refund API (or the local simulator).</summary>
public interface IPayHereRefunds
{
    /// <param name="providerPaymentId">PayHere's payment_id from the notification.</param>
    /// <param name="amount">Amount to return; null refunds the whole payment.</param>
    /// <param name="description">Reason shown to the merchant in PayHere.</param>
    /// <param name="cancellationToken">Cancels the HTTP call.</param>
    Task<RefundOutcome> RefundAsync(string providerPaymentId, decimal? amount, string description, CancellationToken cancellationToken);
}

/// <summary>Success with PayHere's reference, or the reason it failed.</summary>
public sealed record RefundOutcome(bool Succeeded, string? ProviderReference, string? Error)
{
    public static RefundOutcome Ok(string reference) => new(true, reference, null);

    public static RefundOutcome Failed(string error) => new(false, null, error);
}
