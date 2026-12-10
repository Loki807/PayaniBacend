using Microsoft.Extensions.Caching.Memory;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.Tracking.Application;

namespace Payani.Tracking.Api.Hubs;

/// <summary>
/// Who may follow a trip live: Payani admins, the trip's owner and their drivers, and customers booked on it.
/// Booking Service's answer is cached for a few minutes, because watchers reconnect often.
/// </summary>
public sealed class TripAccess(TrackingService tracking, IBookingAccess bookings, IMemoryCache cache)
{
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(5);

    public async Task<bool> CanWatchAsync(ICurrentUser user, Guid tripId, string accessToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.IsAdmin)
        {
            return true;
        }

        if (user.OwnerId is { } ownerId && await tracking.OwnerOfAsync(tripId, cancellationToken) == ownerId)
        {
            return true;
        }

        if (user.UserId is not { } userId || string.IsNullOrEmpty(accessToken))
        {
            return false;
        }

        var key = $"travelling:{userId:N}:{tripId:N}";
        if (cache.TryGetValue(key, out bool allowed))
        {
            return allowed;
        }

        allowed = await bookings.IsTravellingAsync(tripId, accessToken, cancellationToken);
        cache.Set(key, allowed, CacheFor);
        return allowed;
    }
}
