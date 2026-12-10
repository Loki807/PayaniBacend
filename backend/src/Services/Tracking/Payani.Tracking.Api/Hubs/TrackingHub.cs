using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;
using Payani.Tracking.Application;

namespace Payani.Tracking.Api.Hubs;

/// <summary>Messages the server sends to apps watching a trip.</summary>
public interface ITrackingClient
{
    /// <summary>A new vehicle position.</summary>
    Task Position(TripPositionMessage position);

    /// <summary>The trip started, ended or was cancelled.</summary>
    Task Status(TripLiveState state);
}

/// <summary>
/// Live trip tracking at /hubs/tracking. Call <c>Watch(tripId)</c> to receive <c>Position</c> and <c>Status</c>
/// messages for a trip you may follow; it returns the current state at once. The access token goes in the
/// access_token query string, as SignalR clients do. With several Tracking Service instances, Redis carries the
/// messages between them.
/// </summary>
[Authorize(Policy = PayaniPolicies.Authenticated)]
public sealed class TrackingHub(TrackingService tracking, TripAccess access) : Hub<ITrackingClient>
{
    public static string GroupFor(Guid tripId) => $"trip:{tripId:N}";

    public async Task<TripLiveState> Watch(Guid tripId)
    {
        // Inside a hub the request's HttpContext is the connection's, not the current one: read the caller from it.
        var http = Context.GetHttpContext();
        var caller = new HttpCurrentUser(new HttpContextAccessor { HttpContext = http });
        if (!await access.CanWatchAsync(caller, tripId, AccessToken(http), Context.ConnectionAborted))
        {
            throw new HubException(TrackingErrors.Forbidden.Code);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(tripId), Context.ConnectionAborted);
        return await tracking.StateAsync(tripId, Context.ConnectionAborted);
    }

    public Task Unwatch(Guid tripId) => Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(tripId), Context.ConnectionAborted);

    /// <summary>The caller's access token, from the Authorization header or SignalR's access_token query string.</summary>
    public static string AccessToken(HttpContext? http)
    {
        if (http is null)
        {
            return string.Empty;
        }

        var header = http.Request.Headers.Authorization.ToString();
        if (header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return header["Bearer ".Length..].Trim();
        }

        return http.Request.Query["access_token"].ToString();
    }
}

/// <summary>Sends live updates to the trip's SignalR group.</summary>
public sealed class SignalRTripNotifier(IHubContext<TrackingHub, ITrackingClient> hub) : ILiveTripNotifier
{
    public Task PositionAsync(TripPositionMessage position, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(position);
        return hub.Clients.Group(TrackingHub.GroupFor(position.TripId)).Position(position);
    }

    public Task StatusAsync(TripLiveState state, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(state);
        return hub.Clients.Group(TrackingHub.GroupFor(state.TripId)).Status(state);
    }
}
