using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Notifications;

public enum NotificationOutcome
{
    /// <summary>Recorded and acted on.</summary>
    Processed = 1,

    /// <summary>The same notification came again; nothing changed.</summary>
    Duplicate = 2,

    /// <summary>The md5sig or merchant id did not match. Logged, nothing changed.</summary>
    InvalidSignature = 3,

    /// <summary>No payment has this order id.</summary>
    UnknownOrder = 4,

    /// <summary>Recorded, but the payment could not be applied (for example a wrong amount); see the notification.</summary>
    Rejected = 5,
}

/// <summary>
/// Handles PayHere's server-to-server notification (notify_url). It is the only thing that marks a payment paid:
/// the browser return is never trusted. Every notification is stored first, keyed by order, payment id and status,
/// so a repeat is ignored.
/// </summary>
public sealed partial class PayHereNotificationService(
    IPaymentDbContext db,
    IIntegrationEventPublisher events,
    IOptions<PayHereOptions> options,
    TimeProvider time,
    ILogger<PayHereNotificationService> logger)
{
    public const string Provider = "payhere";

    public async Task<NotificationOutcome> HandleAsync(IReadOnlyDictionary<string, string> form, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(form);
        var payHere = options.Value;
        var merchantId = Field(form, "merchant_id");
        var orderId = Field(form, "order_id");
        var paymentId = Field(form, "payment_id");
        var amountText = Field(form, "payhere_amount");
        var currency = Field(form, "payhere_currency");
        var statusText = Field(form, "status_code");
        var signature = Field(form, "md5sig");
        var now = time.GetUtcNow().UtcDateTime;

        var signatureValid = !string.IsNullOrEmpty(orderId)
            && string.Equals(merchantId, payHere.MerchantId, StringComparison.Ordinal)
            && PayHereSignature.IsValidNotify(merchantId, orderId, amountText, currency, statusText, signature, payHere.MerchantSecret ?? string.Empty);
        if (!signatureValid)
        {
            LogInvalidSignature(orderId);
            return NotificationOutcome.InvalidSignature;
        }

        var statusCode = int.TryParse(statusText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedStatus) ? parsedStatus : int.MinValue;
        decimal? amount = decimal.TryParse(amountText, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsedAmount) ? parsedAmount : null;
        var notification = new PaymentNotification(Provider, Truncate(orderId, 20), NullIfEmpty(Truncate(paymentId, 40)), statusCode, amount, NullIfEmpty(Truncate(currency, 3)), signatureValid, Payload(form), now);
        if (await db.Notifications.AnyAsync(item => item.IdempotencyKey == notification.IdempotencyKey, cancellationToken))
        {
            return NotificationOutcome.Duplicate;
        }

        db.Notifications.Add(notification);
        var payment = await db.Payments.FirstOrDefaultAsync(item => item.OrderId == orderId, cancellationToken);
        if (payment is null)
        {
            notification.MarkFailed("No payment has this order id.", now);
            await db.SaveChangesAsync(cancellationToken);
            return NotificationOutcome.UnknownOrder;
        }

        var outcome = NotificationOutcome.Processed;
        try
        {
            switch (statusCode)
            {
                case 2:
                    await SucceedAsync(payment, notification, form, amount ?? 0m, currency, now, cancellationToken);
                    break;
                case 0:
                    // Pending (for example a bank transfer still clearing): wait for the final notification.
                    break;
                case -1:
                    payment.Fail(PaymentStatus.Cancelled, Truncate(Field(form, "status_message"), 300) is { Length: > 0 } cancelled ? cancelled : "Cancelled by the customer.", now);
                    break;
                case -2:
                    payment.Fail(PaymentStatus.Failed, Truncate(Field(form, "status_message"), 300) is { Length: > 0 } failed ? failed : "Payment failed.", now);
                    break;
                case -3:
                    if (payment.Fail(PaymentStatus.ChargedBack, "Charged back by the card holder.", now))
                    {
                        LogChargeback(payment.OrderId);
                        await events.PublishAsync(new PaymentFailed(payment.Id, payment.BookingId, Provider, "Charged back by the card holder."), cancellationToken);
                    }

                    break;
                default:
                    notification.MarkFailed($"Unknown status_code {statusText}.", now);
                    outcome = NotificationOutcome.Rejected;
                    break;
            }

            if (outcome == NotificationOutcome.Processed)
            {
                notification.MarkProcessed(now);
            }
        }
        catch (DomainException exception)
        {
            notification.MarkFailed(exception.Message, now);
            LogRejected(payment.OrderId, exception.Message);
            outcome = NotificationOutcome.Rejected;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two copies arrived at the same moment: the unique key let only one in.
            if (await IsDuplicateAsync(notification.IdempotencyKey, cancellationToken))
            {
                return NotificationOutcome.Duplicate;
            }

            throw;
        }

        return outcome;
    }

    private async Task SucceedAsync(Domain.Payment payment, PaymentNotification notification, IReadOnlyDictionary<string, string> form, decimal amount, string currency, DateTime now, CancellationToken cancellationToken)
    {
        if (!string.Equals(currency, payment.Currency, StringComparison.Ordinal))
        {
            throw new DomainException("payment.currency_mismatch", $"Paid in {currency} but expected {payment.Currency}.");
        }

        if (!payment.Succeed(notification.ProviderPaymentId, NullIfEmpty(Truncate(Field(form, "method"), 20)), NullIfEmpty(Truncate(Field(form, "card_no"), 20)), amount, now))
        {
            return;
        }

        var charge = await db.Charges.FirstOrDefaultAsync(item => item.Id == payment.BookingId, cancellationToken);
        if (charge is not null && !charge.MarkPaid(payment.Id))
        {
            // The customer paid twice (two tabs or a retry): keep the first, return the second in full.
            LogDuplicatePayment(payment.OrderId);
            db.Refunds.Add(new Refund(payment.Id, payment.BookingId, payment.Amount, payment.Currency, "Duplicate payment for the same booking.", null));
            return;
        }

        await events.PublishAsync(new PaymentSucceeded(payment.Id, payment.BookingId, payment.Amount, payment.Currency, Provider, notification.ProviderPaymentId ?? payment.OrderId), cancellationToken);
    }

    private async Task<bool> IsDuplicateAsync(string key, CancellationToken cancellationToken) =>
        await db.Notifications.AsNoTracking().AnyAsync(item => item.IdempotencyKey == key, cancellationToken);

    private static string Field(IReadOnlyDictionary<string, string> form, string name) =>
        form.TryGetValue(name, out var value) ? value.Trim() : string.Empty;

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>The raw fields for support, without the signature.</summary>
    private static string Payload(IReadOnlyDictionary<string, string> form)
    {
        var builder = new StringBuilder();
        foreach (var (key, value) in form.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (key is "md5sig")
            {
                continue;
            }

            builder.Append(key).Append('=').Append(value).Append('&');
        }

        var text = builder.ToString().TrimEnd('&');
        return text.Length <= 4000 ? text : text[..4000];
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "PayHere notification with an invalid signature for order {OrderId} ignored")]
    private partial void LogInvalidSignature(string orderId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "PayHere notification for order {OrderId} rejected: {Reason}")]
    private partial void LogRejected(string orderId, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Second successful payment {OrderId} for one booking: refunding it")]
    private partial void LogDuplicatePayment(string orderId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Chargeback on order {OrderId}")]
    private partial void LogChargeback(string orderId);
}
