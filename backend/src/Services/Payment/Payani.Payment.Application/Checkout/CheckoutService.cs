using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Application.Results;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;
using Payani.Payment.Domain;
using PaymentEntity = Payani.Payment.Domain.Payment;

namespace Payani.Payment.Application.Checkout;

public sealed record StartCheckoutRequest(Guid BookingId);

/// <summary>
/// The app or website posts <see cref="Fields"/> as an HTML form (method POST) to <see cref="ActionUrl"/>, which opens
/// PayHere's payment page. The booking is confirmed when PayHere's server notification arrives, not on return.
/// </summary>
public sealed record CheckoutResponse(
    Guid PaymentId,
    string OrderId,
    string ActionUrl,
    IReadOnlyDictionary<string, string> Fields,
    decimal Amount,
    string Currency,
    DateTime? PayBeforeUtc,
    PayHereMode Mode);

public sealed class CheckoutService(IPaymentDbContext db, IOptions<PayHereOptions> options, TimeProvider time)
{
    public async Task<Result<CheckoutResponse>> StartAsync(Guid userId, StartCheckoutRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var charge = await db.Charges.FirstOrDefaultAsync(item => item.Id == request.BookingId && item.PayerUserId == userId, cancellationToken);
        if (charge is null)
        {
            return PaymentErrors.BookingNotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        if (charge.IsPaid)
        {
            return PaymentErrors.AlreadyPaid;
        }

        if (charge.Status != ChargeStatus.Open || charge.PaymentMethod != BuildingBlocks.Contracts.Common.PaymentMethod.PayHere || charge.TotalAmount <= 0)
        {
            return PaymentErrors.NotPayable;
        }

        if (!charge.CanCheckout(now))
        {
            return PaymentErrors.HoldExpired;
        }

        var settings = await db.Settings.AsNoTracking().FirstOrDefaultAsync(cancellationToken);
        if (settings is { PayHereEnabled: false })
        {
            return PaymentErrors.PayHereOff;
        }

        var payHere = options.Value;
        var payment = PaymentEntity.Start(charge.Id, charge.Reference, charge.NextAttempt(), charge.PayerUserId, charge.OwnerId, charge.PaymentMethod, charge.TotalAmount, charge.Currency);
        db.Payments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        return new CheckoutResponse(payment.Id, payment.OrderId, payHere.CheckoutUrl, BuildFields(charge, payment, payHere), payment.Amount, payment.Currency, charge.HoldExpiresAt, payHere.Mode);
    }

    internal static Dictionary<string, string> BuildFields(BookingCharge charge, PaymentEntity payment, PayHereOptions payHere)
    {
        var (firstName, lastName) = SplitName(charge.ContactName);
        var merchantId = payHere.MerchantId ?? string.Empty;
        var notifyUrl = payHere.Mode == PayHereMode.Simulator
            ? payHere.PublicBaseUrl.TrimEnd('/') + "/api/payment/webhooks/payhere"
            : payHere.NotifyUrl ?? string.Empty;
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["merchant_id"] = merchantId,
            ["return_url"] = payHere.ReturnUrl.Replace("{bookingId}", charge.Id.ToString(), StringComparison.Ordinal),
            ["cancel_url"] = payHere.CancelUrl.Replace("{bookingId}", charge.Id.ToString(), StringComparison.Ordinal),
            ["notify_url"] = notifyUrl,
            ["first_name"] = firstName,
            ["last_name"] = lastName,
            ["email"] = string.IsNullOrWhiteSpace(charge.ContactEmail) ? payHere.FallbackEmail : charge.ContactEmail,
            ["phone"] = charge.ContactPhone,
            ["address"] = payHere.DefaultAddress,
            ["city"] = payHere.DefaultCity,
            ["country"] = "Sri Lanka",
            ["order_id"] = payment.OrderId,
            ["items"] = $"Payani booking {charge.Reference} ({charge.SeatCount} seat{(charge.SeatCount == 1 ? string.Empty : "s")})",
            ["currency"] = payment.Currency,
            ["amount"] = PayHereSignature.FormatAmount(payment.Amount),
            ["hash"] = PayHereSignature.CheckoutHash(merchantId, payment.OrderId, payment.Amount, payment.Currency, payHere.MerchantSecret ?? string.Empty),
            ["custom_1"] = charge.Id.ToString(),
            ["platform"] = "payani",
        };
    }

    private static (string First, string Last) SplitName(string name)
    {
        var parts = name.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => ("Payani", "Customer"),
            1 => (parts[0], parts[0]),
            _ => (parts[0], parts[1]),
        };
    }
}
