using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Sms;

/// <summary>SMS settings (section "Sms"). The API key and sender id come from user-secrets or environment variables.</summary>
public sealed class SmsOptions
{
    public const string SectionName = "Sms";

    /// <summary>TextLk sends through Text.lk; Log writes messages to the log (Development and tests only).</summary>
    public SmsProvider Provider { get; set; } = SmsProvider.TextLk;

    public TextLkOptions TextLk { get; set; } = new();
}

public enum SmsProvider
{
    TextLk = 1,
    Log = 2,
}

public sealed class TextLkOptions
{
    [Url]
    public string BaseUrl { get; set; } = "https://app.text.lk/api/v3/";

    /// <summary>The API token from the Text.lk dashboard (Developers → API). Secret.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>The approved sender id (up to 11 letters or digits), for example "Payani".</summary>
    public string SenderId { get; set; } = string.Empty;

    [Range(2, 60)]
    public int TimeoutSeconds { get; set; } = 15;
}

/// <summary>
/// Sends SMS with the Text.lk HTTP API v3 (POST sms/send). Sinhala and Tamil text is sent as is; Text.lk bills
/// Unicode messages per 70 characters.
/// </summary>
public sealed partial class TextLkSmsSender(HttpClient http, IOptions<SmsOptions> options, ILogger<TextLkSmsSender> logger) : ISmsSender
{
    public async Task<DeliveryResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        var settings = options.Value.TextLk;
        var recipient = phoneNumber.TrimStart('+');
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("sms/send", UriKind.Relative))
            {
                Content = JsonContent.Create(new TextLkSendRequest(recipient, settings.SenderId, "plain", text)),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            TextLkResponse? parsed = null;
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{'))
            {
                parsed = JsonSerializer.Deserialize<TextLkResponse>(body);
            }

            if (response.IsSuccessStatusCode && string.Equals(parsed?.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return DeliveryResult.Sent(parsed?.Data?.Uid);
            }

            var error = $"Text.lk {(int)response.StatusCode}: {parsed?.Message ?? Shorten(body)}";
            LogRejected(error);
            return DeliveryResult.Failed(error);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnreachable(exception);
            return DeliveryResult.Failed($"Text.lk could not be reached: {exception.Message}");
        }
    }

    private static string Shorten(string text) => text.Length > 300 ? text[..300] : text;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Text.lk refused an SMS: {Error}")]
    private partial void LogRejected(string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "Text.lk could not be reached")]
    private partial void LogUnreachable(Exception exception);

    private sealed record TextLkSendRequest(
        [property: JsonPropertyName("recipient")] string Recipient,
        [property: JsonPropertyName("sender_id")] string SenderId,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("message")] string Message);

    private sealed record TextLkResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("data")] TextLkData? Data);

    private sealed record TextLkData([property: JsonPropertyName("uid")] string? Uid);
}
