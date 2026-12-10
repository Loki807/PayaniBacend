using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;
using Payani.Tracking.Api.Hubs;
using Payani.Tracking.Application;

namespace Payani.Tracking.Api.Endpoints;

/// <summary>GPS uploads from the driver app and the live state of a trip.</summary>
public static class TrackingEndpoints
{
    public static IEndpointRouteBuilder MapTrackingEndpoints(this IEndpointRouteBuilder app)
    {
        var trips = app.MapGroup("/api/tracking/trips").WithTags("Live tracking");

        trips.MapGet("/{tripId:guid}", async (Guid tripId, HttpContext http, ICurrentUser user, TripAccess access, TrackingService tracking, CancellationToken cancellationToken) =>
                await access.CanWatchAsync(user, tripId, TrackingHub.AccessToken(http), cancellationToken)
                    ? Results.Ok(await tracking.StateAsync(tripId, cancellationToken))
                    : TrackingErrors.Forbidden.ToProblem())
            .RequireAuthorization(PayaniPolicies.Authenticated)
            .WithSummary("Where the vehicle is now. For customers booked on the trip, its owner and drivers, and admins. Live updates: SignalR hub /hubs/tracking.")
            .Produces<TripLiveState>()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        trips.MapPost("/{tripId:guid}/positions", async (Guid tripId, PositionBatch batch, TrackingService tracking, CancellationToken cancellationToken) =>
                (await tracking.RecordAsync(tripId, batch, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Fleet)
            .WithTags("Driver app: GPS")
            .WithSummary("Upload GPS fixes of a running trip (up to 200 at a time; a backlog after losing signal is fine)")
            .Produces<PositionBatchResult>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        app.MapGet("/api/tracking/admin/running", async (TrackingService tracking, CancellationToken cancellationToken) =>
                Results.Ok(await tracking.RunningAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .WithTags("Admin: live tracking")
            .WithSummary("Trips running now with their last position")
            .Produces<IReadOnlyList<TripLiveState>>();

        return app;
    }
}
