using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Push;

/// <summary>Push settings (section "Push").</summary>
public sealed class PushOptions
{
    public const string SectionName = "Push";

    /// <summary>Expo sends through the Expo push service; Log writes pushes to the log.</summary>
    public PushProvider Provider { get; set; } = PushProvider.Expo;

    [Url]
    public string ExpoBaseUrl { get; set; } = "https://exp.host/--/api/v2/";

    /// <summary>Only needed when "enhanced push security" is turned on for the Expo project. Secret.</summary>
    public string? ExpoAccessToken { get; set; }

    /// <summary>The Android notification channel the apps create.</summary>
    public string AndroidChannelId { get; set; } = "default";

    [Range(2, 60)]
    public int TimeoutSeconds { get; set; } = 15;
}

public enum PushProvider
{
    Expo = 1,
    Log = 2,
}

/// <summary>
/// Sends pushes with the Expo push API (POST push/send, up to 100 messages a call). Expo hands them to Firebase Cloud
/// Messaging on Android and APNs on iOS, using the credentials stored in the Expo project.
/// </summary>
public sealed partial class ExpoPushSender(HttpClient http, IOptions<PushOptions> options, ILogger<ExpoPushSender> logger) : IPushSender
{
    private const int MaxPerRequest = 100;

    public async Task<IReadOnlyList<DeliveryResult>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var results = new List<DeliveryResult>(messages.Count);
        foreach (var chunk in messages.Chunk(MaxPerRequest))
        {
            results.AddRange(await SendChunkAsync(chunk, cancellationToken));
        }

        return results;
    }

    private async Task<IReadOnlyList<DeliveryResult>> SendChunkAsync(PushMessage[] chunk, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        try
        {
            var payload = chunk.Select(message => new ExpoMessage(message.Token, message.Title, message.Body, message.Data, "default", "high", settings.AndroidChannelId)).ToList();
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("push/send", UriKind.Relative)) { Content = JsonContent.Create(payload) };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            if (!string.IsNullOrWhiteSpace(settings.ExpoAccessToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ExpoAccessToken);
            }

            using var response = await http.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            var parsed = body.TrimStart().StartsWith('{') ? JsonSerializer.Deserialize<ExpoResponse>(body) : null;
            if (!response.IsSuccessStatusCode || parsed?.Data is null || parsed.Data.Count != chunk.Length)
            {
                var error = $"Expo push {(int)response.StatusCode}: {parsed?.Errors?.FirstOrDefault()?.Message ?? Shorten(body)}";
                LogRejected(error);
                return Enumerable.Repeat(DeliveryResult.Failed(error), chunk.Length).ToList();
            }

            return parsed.Data.Select(ticket => ticket.Status == "ok"
                    ? DeliveryResult.Sent(ticket.Id)
                    : ticket.Details?.Error == "DeviceNotRegistered"
                        ? DeliveryResult.Gone(ticket.Message ?? "DeviceNotRegistered")
                        : DeliveryResult.Failed($"{ticket.Details?.Error ?? "error"}: {ticket.Message}"))
                .ToList();
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            LogUnreachable(exception);
            return Enumerable.Repeat(DeliveryResult.Failed($"The Expo push service could not be reached: {exception.Message}"), chunk.Length).ToList();
        }
    }

    private static string Shorten(string text) => text.Length > 300 ? text[..300] : text;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The Expo push service refused pushes: {Error}")]
    private partial void LogRejected(string error);

    [LoggerMessage(Level = LogLevel.Error, Message = "The Expo push service could not be reached")]
    private partial void LogUnreachable(Exception exception);

    private sealed record ExpoMessage(
        [property: JsonPropertyName("to")] string To,
        [property: JsonPropertyName("title")] string Title,
        [property: JsonPropertyName("body")] string Body,
        [property: JsonPropertyName("data")] IReadOnlyDictionary<string, string> Data,
        [property: JsonPropertyName("sound")] string Sound,
        [property: JsonPropertyName("priority")] string Priority,
        [property: JsonPropertyName("channelId")] string ChannelId);

    private sealed record ExpoResponse(
        [property: JsonPropertyName("data")] IReadOnlyList<ExpoTicket>? Data,
        [property: JsonPropertyName("errors")] IReadOnlyList<ExpoError>? Errors);

    private sealed record ExpoTicket(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("id")] string? Id,
        [property: JsonPropertyName("message")] string? Message,
        [property: JsonPropertyName("details")] ExpoTicketDetails? Details);

    private sealed record ExpoTicketDetails([property: JsonPropertyName("error")] string? Error);

    private sealed record ExpoError([property: JsonPropertyName("message")] string? Message);
}
