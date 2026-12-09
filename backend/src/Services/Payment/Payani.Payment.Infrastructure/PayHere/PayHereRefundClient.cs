using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.Payment.Application.Abstractions;
using Payani.Payment.Application.Common;

namespace Payani.Payment.Infrastructure.PayHere;

/// <summary>
/// PayHere Merchant API refunds (https://support.payhere.lk/api-&amp;-mobile-sdk/refund-api):
/// 1. POST merchant/v1/oauth/token with Basic base64(AppId:AppSecret) and grant_type=client_credentials.
/// 2. POST merchant/v1/payment/refund with the bearer token and { payment_id, description, amount? }.
/// In Simulator mode nothing is sent and the refund succeeds at once.
/// </summary>
public sealed partial class PayHereRefundClient(HttpClient http, IOptions<PayHereOptions> options, TimeProvider time, ILogger<PayHereRefundClient> logger) : IPayHereRefunds
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<RefundOutcome> RefundAsync(string providerPaymentId, decimal? amount, string description, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (settings.Mode == PayHereMode.Simulator)
        {
            return RefundOutcome.Ok($"SIM-R-{time.GetUtcNow():yyyyMMddHHmmss}-{providerPaymentId}");
        }

        if (string.IsNullOrWhiteSpace(settings.AppId) || string.IsNullOrWhiteSpace(settings.AppSecret))
        {
            return RefundOutcome.Failed("PayHere:AppId and PayHere:AppSecret are not set, so refunds cannot be sent.");
        }

        try
        {
            var token = await TokenAsync(settings, cancellationToken);
            if (token is null)
            {
                return RefundOutcome.Failed("PayHere did not issue an access token. Check PayHere:AppId and PayHere:AppSecret.");
            }

            var body = new Dictionary<string, object> { ["payment_id"] = providerPaymentId, ["description"] = description.Length <= 200 ? description : description[..200] };
            if (amount is { } partial)
            {
                body["amount"] = decimal.Parse(partial.ToString("0.00", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(settings.MerchantApiBaseUrl + "payment/refund"))
            {
                Content = JsonContent.Create(body),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await http.SendAsync(request, cancellationToken);
            var result = await response.Content.ReadFromJsonAsync<RefundReply>(Json, cancellationToken);
            if (response.IsSuccessStatusCode && result is { Status: 1 })
            {
                return RefundOutcome.Ok(result.Data?.ToString() ?? providerPaymentId);
            }

            return RefundOutcome.Failed(result?.Msg ?? $"PayHere answered {(int)response.StatusCode}.");
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogPayHereDown(exception);
            return RefundOutcome.Failed("PayHere could not be reached: " + exception.Message);
        }
    }

    private async Task<string?> TokenAsync(PayHereOptions settings, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(settings.MerchantApiBaseUrl + "oauth/token"))
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("grant_type", "client_credentials")]),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{settings.AppId}:{settings.AppSecret}")));
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var token = await response.Content.ReadFromJsonAsync<TokenReply>(Json, cancellationToken);
        return token?.AccessToken;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "PayHere refund call failed")]
    private partial void LogPayHereDown(Exception exception);

    private sealed record TokenReply([property: JsonPropertyName("access_token")] string? AccessToken);

    private sealed record RefundReply(int Status, string? Msg, JsonElement? Data);
}
