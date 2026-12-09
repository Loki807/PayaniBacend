using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.Infrastructure.Trips;

/// <summary>Where Trip Service lives (section "TripApi"). "http://trip-api" is resolved by service discovery.</summary>
public sealed class TripApiOptions
{
    public const string SectionName = "TripApi";

    public string BaseUrl { get; set; } = "http://trip-api";

    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>Calls Trip Service's segment quote (fare, sellable seats, pickup/drop points, refund rules).</summary>
public sealed partial class TripCatalogClient(HttpClient http, ILogger<TripCatalogClient> logger) : ITripCatalog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<Result<TripSegmentQuote>> QuoteAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string languageCode, CancellationToken cancellationToken)
    {
        var query = new List<string> { $"lang={Uri.EscapeDataString(languageCode)}" };
        if (fromStopId is { } from)
        {
            query.Add($"fromStopId={from}");
        }

        if (toStopId is { } to)
        {
            query.Add($"toStopId={to}");
        }

        try
        {
            using var response = await http.GetAsync(new Uri($"api/trip/trips/{tripId}/quote?{string.Join('&', query)}", UriKind.Relative), cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var quote = await response.Content.ReadFromJsonAsync<TripSegmentQuote>(Json, cancellationToken);
                return quote is null ? BookingErrors.TripUnavailable : quote;
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return BookingErrors.TripNotFound;
            }

            if (response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.Conflict or HttpStatusCode.BadRequest)
            {
                var problem = await ReadProblemAsync(response, cancellationToken);
                return problem is { Code: { Length: > 0 } code } ? Error.BusinessRule(code, problem.Title ?? BookingErrors.TripNotBookable.Message) : BookingErrors.TripNotBookable;
            }

            LogTripServiceStatus((int)response.StatusCode, tripId);
            return BookingErrors.TripUnavailable;
        }
        catch (HttpRequestException exception)
        {
            LogTripServiceDown(exception, tripId);
            return BookingErrors.TripUnavailable;
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogTripServiceDown(exception, tripId);
            return BookingErrors.TripUnavailable;
        }
    }

    private static async Task<ProblemBody?> ReadProblemAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<ProblemBody>(Json, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trip Service answered {Status} for the quote of trip {TripId}")]
    private partial void LogTripServiceStatus(int status, Guid tripId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Trip Service could not be reached for the quote of trip {TripId}")]
    private partial void LogTripServiceDown(Exception exception, Guid tripId);

    private sealed record ProblemBody(string? Title, string? Code);
}
