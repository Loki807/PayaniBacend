using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Common;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.Infrastructure.Trips;

/// <summary>Where Trip Service lives (section "TripApi"). "http://trip-api" is resolved by service discovery.</summary>
public sealed class TripApiOptions
{
    public const string SectionName = "TripApi";

    public string BaseUrl { get; set; } = "http://trip-api";

    public int TimeoutSeconds { get; set; } = 10;
}

/// <summary>
/// Calls Trip Service: the segment quote (fare, sellable seats, pickup/drop points, refund rules), airport transfer
/// rates, refund rules for hires and, with the caller's own token, the owner's fleet.
/// </summary>
public sealed partial class TripCatalogClient(HttpClient http, IHttpContextAccessor httpContext, ILogger<TripCatalogClient> logger) : ITripCatalog
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public async Task<Result<IReadOnlyList<TransferRateInfo>>> TransferRatesAsync(Guid airportStopId, int passengers, string languageCode, CancellationToken cancellationToken)
    {
        var uri = new Uri($"api/trip/transfers?airportStopId={airportStopId}&passengers={passengers}&lang={Uri.EscapeDataString(languageCode)}", UriKind.Relative);
        var options = await GetAsync<List<TransferOptionBody>>(uri, null, cancellationToken);
        return options.IsFailure
            ? options.Error
            : options.Value.Select(option => new TransferRateInfo(option.Id, option.OwnerId, option.OperatorName, option.Airport.Id, option.Destination, option.VehicleType, option.MaxPassengers, option.HasAirConditioning, option.Price)).ToList();
    }

    public async Task<Result<IReadOnlyList<RefundRule>>> RefundRulesAsync(TripType tripType, CancellationToken cancellationToken)
    {
        var policy = await GetAsync<PolicyBody>(new Uri($"api/trip/cancellation-policy?tripType={(int)tripType}", UriKind.Relative), null, cancellationToken);
        if (policy.IsFailure)
        {
            // No policy set up for this trip type: nothing is refunded except when the operator cancels.
            return policy.Error.Type == ErrorType.NotFound ? Array.Empty<RefundRule>() : policy.Error;
        }

        return policy.Value.Rules.Select(rule => new RefundRule(rule.MinHoursBeforeDeparture, rule.RefundPercent)).ToList();
    }

    public async Task<Result<OwnerFleetInfo>> OwnerFleetAsync(CancellationToken cancellationToken)
    {
        var authorization = httpContext.HttpContext?.Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(authorization) || !AuthenticationHeaderValue.TryParse(authorization, out var header))
        {
            return BookingErrors.TripUnavailable;
        }

        var fleet = await GetAsync<OwnerFleetBody>(new Uri("api/trip/owner/fleet", UriKind.Relative), header, cancellationToken);
        return fleet.IsFailure
            ? fleet.Error
            : new OwnerFleetInfo(
                fleet.Value.OwnerId,
                fleet.Value.BusinessName,
                fleet.Value.IsActive,
                fleet.Value.Vehicles.Select(vehicle => new OwnerVehicleInfo(vehicle.VehicleId, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.SeatCount, vehicle.HasAirConditioning, vehicle.IsActive)).ToList());
    }

    private async Task<Result<T>> GetAsync<T>(Uri uri, AuthenticationHeaderValue? authorization, CancellationToken cancellationToken)
        where T : class
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = authorization;
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadFromJsonAsync<T>(Json, cancellationToken);
                return body is null ? BookingErrors.TripUnavailable : body;
            }

            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return BookingErrors.TripNotFound;
            }

            LogTripServiceCall((int)response.StatusCode, uri.OriginalString);
            return BookingErrors.TripUnavailable;
        }
        catch (HttpRequestException exception)
        {
            LogTripServiceCallFailed(exception, uri.OriginalString);
            return BookingErrors.TripUnavailable;
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogTripServiceCallFailed(exception, uri.OriginalString);
            return BookingErrors.TripUnavailable;
        }
        catch (JsonException exception)
        {
            LogTripServiceCallFailed(exception, uri.OriginalString);
            return BookingErrors.TripUnavailable;
        }
    }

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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trip Service answered {Status} for {Path}")]
    private partial void LogTripServiceCall(int status, string path);

    [LoggerMessage(Level = LogLevel.Error, Message = "Trip Service call {Path} failed")]
    private partial void LogTripServiceCallFailed(Exception exception, string path);

    private sealed record ProblemBody(string? Title, string? Code);

    private sealed record StopBody(Guid Id, string Code, string Name);

    private sealed record TransferOptionBody(Guid Id, Guid OwnerId, string OperatorName, StopBody Airport, Guid? DestinationStopId, string Destination, VehicleType VehicleType, int MaxPassengers, bool HasAirConditioning, decimal Price, string Currency);

    private sealed record PolicyRuleBody(int MinHoursBeforeDeparture, decimal RefundPercent);

    private sealed record PolicyBody(Guid Id, string Name, List<PolicyRuleBody> Rules);

    private sealed record VehicleBody(Guid VehicleId, string RegistrationNumber, VehicleType VehicleType, int SeatCount, bool HasAirConditioning, bool IsActive);

    private sealed record OwnerFleetBody(Guid OwnerId, string BusinessName, bool IsActive, List<VehicleBody> Vehicles);
}
