namespace Payani.Payment.Application.Common;

public enum PayHereMode
{
    /// <summary>No PayHere account needed: a local test page plays PayHere (pay, cancel or fail) and signs the notification.</summary>
    Simulator = 0,

    /// <summary>sandbox.payhere.lk with a sandbox merchant account.</summary>
    Sandbox = 1,

    /// <summary>www.payhere.lk: real money.</summary>
    Live = 2,
}

/// <summary>
/// PayHere settings (section "PayHere"). MerchantSecret and AppSecret are secrets: keep them in user-secrets
/// or environment variables (PayHere__MerchantSecret, PayHere__AppSecret), never in appsettings.
/// </summary>
public sealed class PayHereOptions
{
    public const string SectionName = "PayHere";

    public PayHereMode Mode { get; set; } = PayHereMode.Simulator;

    public string? MerchantId { get; set; }

    /// <summary>Merchant secret for the domain/app (PayHere → Settings → Domains &amp; Credentials).</summary>
    public string? MerchantSecret { get; set; }

    /// <summary>Business app id and secret for the Merchant API (refunds). PayHere → Settings → API Keys.</summary>
    public string? AppId { get; set; }

    public string? AppSecret { get; set; }

    /// <summary>
    /// Public URL PayHere posts payment results to, for example https://api.payani.lk/api/payment/webhooks/payhere.
    /// For local sandbox testing use a tunnel such as ngrok.
    /// </summary>
    public string? NotifyUrl { get; set; }

    /// <summary>Where PayHere sends the customer after paying; {bookingId} is replaced.</summary>
    public string ReturnUrl { get; set; } = "http://localhost:4200/booking/{bookingId}/done";

    /// <summary>Where PayHere sends the customer after cancelling; {bookingId} is replaced.</summary>
    public string CancelUrl { get; set; } = "http://localhost:4200/booking/{bookingId}/payment";

    /// <summary>This service's public base URL as the browser sees it (simulator only), for example http://localhost:5100.</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:5100";

    /// <summary>PayHere requires an email, address and city; these are sent when the booking has none.</summary>
    public string FallbackEmail { get; set; } = "payments@payani.lk";

    public string DefaultAddress { get; set; } = "Online booking";

    public string DefaultCity { get; set; } = "Colombo";

    public string CheckoutUrl => Mode switch
    {
        PayHereMode.Live => "https://www.payhere.lk/pay/checkout",
        PayHereMode.Sandbox => "https://sandbox.payhere.lk/pay/checkout",
        _ => PublicBaseUrl.TrimEnd('/') + "/api/payment/simulator/checkout",
    };

    public string MerchantApiBaseUrl => Mode == PayHereMode.Live ? "https://www.payhere.lk/merchant/v1/" : "https://sandbox.payhere.lk/merchant/v1/";

    /// <summary>Settings that must be present outside the simulator; returns the missing keys.</summary>
    public IReadOnlyList<string> MissingForProvider()
    {
        if (Mode == PayHereMode.Simulator)
        {
            return [];
        }

        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(MerchantId))
        {
            missing.Add("PayHere:MerchantId");
        }

        if (string.IsNullOrWhiteSpace(MerchantSecret))
        {
            missing.Add("PayHere:MerchantSecret");
        }

        if (string.IsNullOrWhiteSpace(NotifyUrl))
        {
            missing.Add("PayHere:NotifyUrl");
        }

        return missing;
    }
}
