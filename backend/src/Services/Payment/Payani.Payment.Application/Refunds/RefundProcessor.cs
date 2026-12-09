using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Refunds;

/// <summary>
/// Sends queued refunds to PayHere (a background job every minute). A failed refund is tried again up to
/// <see cref="MaxAutomaticAttempts"/> times, then waits for finance to retry it from the admin panel.
/// </summary>
public sealed partial class RefundProcessor(
    IPaymentDbContext db,
    IPayHereRefunds payHere,
    IIntegrationEventPublisher events,
    TimeProvider time,
    ILogger<RefundProcessor> logger)
{
    public const int MaxAutomaticAttempts = 5;

    public async Task<int> ProcessQueuedAsync(CancellationToken cancellationToken)
    {
        var retryBefore = time.GetUtcNow().UtcDateTime.AddMinutes(-5);
        var ids = await db.Refunds.AsNoTracking()
            .Where(refund => refund.Status == RefundStatus.Requested ||
                             (refund.Status == RefundStatus.Failed && refund.Attempts < MaxAutomaticAttempts && refund.ProcessedAt < retryBefore))
            .OrderBy(refund => refund.CreatedAt)
            .Select(refund => refund.Id)
            .Take(50)
            .ToListAsync(cancellationToken);
        var done = 0;
        foreach (var id in ids)
        {
            if (await ProcessAsync(id, cancellationToken))
            {
                done++;
            }
        }

        return done;
    }

    /// <summary>Finance asks to try a failed refund again.</summary>
    public async Task<Result> RetryAsync(Guid refundId, CancellationToken cancellationToken)
    {
        var refund = await db.Refunds.AsNoTracking().FirstOrDefaultAsync(item => item.Id == refundId, cancellationToken);
        if (refund is null)
        {
            return PaymentErrors.RefundNotFound;
        }

        if (refund.Status != RefundStatus.Failed)
        {
            return PaymentErrors.RefundNotRetryable;
        }

        await ProcessAsync(refundId, cancellationToken);
        return Result.Success();
    }

    private async Task<bool> ProcessAsync(Guid refundId, CancellationToken cancellationToken)
    {
        var refund = await db.Refunds.FirstOrDefaultAsync(item => item.Id == refundId, cancellationToken);
        if (refund is null || refund.Status is RefundStatus.Succeeded or RefundStatus.Processing)
        {
            return false;
        }

        var payment = await db.Payments.FirstAsync(item => item.Id == refund.PaymentId, cancellationToken);
        refund.StartProcessing();
        try
        {
            // Saving "Processing" first means a crash mid-call never sends the same refund twice.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }

        var now = time.GetUtcNow().UtcDateTime;
        RefundOutcome outcome;
        if (string.IsNullOrEmpty(payment.ProviderPaymentId))
        {
            outcome = RefundOutcome.Failed("The payment has no PayHere payment id.");
        }
        else
        {
            var full = refund.Amount == payment.Amount - payment.RefundedAmount && payment.RefundedAmount == 0;
            outcome = await payHere.RefundAsync(payment.ProviderPaymentId, full ? null : refund.Amount, $"{payment.BookingReference}: {refund.Reason}", cancellationToken);
        }

        if (outcome.Succeeded)
        {
            refund.Succeed(outcome.ProviderReference ?? string.Empty, now);
            payment.RecordRefund(refund.Amount);
            await events.PublishAsync(new RefundIssued(refund.Id, payment.Id, refund.BookingId, refund.Amount, refund.Currency, outcome.ProviderReference ?? string.Empty), cancellationToken);
            LogRefunded(payment.BookingReference, refund.Amount);
        }
        else
        {
            var reason = outcome.Error ?? "PayHere refused the refund.";
            refund.Fail(reason.Length <= 500 ? reason : reason[..500], now);
            LogRefundFailed(payment.BookingReference, refund.Attempts, reason);
        }

        await db.SaveChangesAsync(cancellationToken);
        return outcome.Succeeded;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Refunded {Amount} for booking {Reference}")]
    private partial void LogRefunded(string reference, decimal amount);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refund for booking {Reference} failed (attempt {Attempt}): {Reason}")]
    private partial void LogRefundFailed(string reference, int attempt, string reason);
}
