using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Payani.Tracking.Application;

namespace Payani.Tracking.Infrastructure.Bookings;

/// <summary>Where Booking Service lives (section "BookingApi"). "http://booking-api" is resolved by service discovery.</summary>
public sealed class BookingApiOptions
{
    public const string SectionName = "BookingApi";

    public string BaseUrl { get; set; } = "http://booking-api";

    public int TimeoutSeconds { get; set; } = 5;
}

/// <summary>Calls Booking Service's "am I travelling on this trip" check with the caller's token.</summary>
public sealed partial class BookingAccessClient(HttpClient http, ILogger<BookingAccessClient> logger) : IBookingAccess
{
    public async Task<bool> IsTravellingAsync(Guid tripId, string accessToken, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri($"api/booking/trips/{tripId}/travelling", UriKind.Relative));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK)
            {
                return true;
            }

            if (response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
            {
                LogUnexpected((int)response.StatusCode, tripId);
            }

            return false;
        }
        catch (HttpRequestException exception)
        {
            LogDown(exception, tripId);
            return false;
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogDown(exception, tripId);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Booking Service answered {Status} for the travel check of trip {TripId}")]
    private partial void LogUnexpected(int status, Guid tripId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Booking Service could not be reached for the travel check of trip {TripId}")]
    private partial void LogDown(Exception exception, Guid tripId);
}
