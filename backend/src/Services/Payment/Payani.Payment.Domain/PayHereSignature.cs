using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Payani.Payment.Domain;

/// <summary>
/// PayHere's MD5 signatures (https://support.payhere.lk/api-&amp;-mobile-sdk/checkout-api).
/// Checkout hash = UPPER(MD5(merchant_id + order_id + amount + currency + UPPER(MD5(merchant_secret)))).
/// Notify md5sig = UPPER(MD5(merchant_id + order_id + payhere_amount + payhere_currency + status_code + UPPER(MD5(merchant_secret)))).
/// Amounts always have two decimals and no thousands separator.
/// </summary>
public static class PayHereSignature
{
    public static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    public static string CheckoutHash(string merchantId, string orderId, decimal amount, string currency, string merchantSecret) =>
        Md5Upper(merchantId + orderId + FormatAmount(amount) + currency + Md5Upper(merchantSecret));

    /// <summary>The md5sig PayHere should send; pass payhere_amount exactly as received.</summary>
    public static string NotifySignature(string merchantId, string orderId, string payhereAmount, string currency, string statusCode, string merchantSecret) =>
        Md5Upper(merchantId + orderId + payhereAmount + currency + statusCode + Md5Upper(merchantSecret));

    /// <summary>Constant-time comparison of a received md5sig with the expected one.</summary>
    public static bool IsValidNotify(string merchantId, string orderId, string payhereAmount, string currency, string statusCode, string md5sig, string merchantSecret)
    {
        var expected = Encoding.ASCII.GetBytes(NotifySignature(merchantId, orderId, payhereAmount, currency, statusCode, merchantSecret));
        var received = Encoding.ASCII.GetBytes((md5sig ?? string.Empty).Trim().ToUpperInvariant());
        return CryptographicOperations.FixedTimeEquals(expected, received);
    }

    private static string Md5Upper(string value)
    {
#pragma warning disable CA5351 // PayHere's protocol mandates MD5; it is a message signature here, not password storage.
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(value));
#pragma warning restore CA5351
        return Convert.ToHexString(hash);
    }
}
