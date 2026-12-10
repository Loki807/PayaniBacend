using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;
using Payani.Trip.Application.Fleet;
using Payani.Trip.Application.Listing;

namespace Payani.Trip.Api.Endpoints;

/// <summary>The trip day in the driver app, for owners and their drivers.</summary>
public static class FleetTripEndpoints
{
    public static IEndpointRouteBuilder MapFleetTripEndpoints(this IEndpointRouteBuilder app)
    {
        var fleet = app.MapGroup("/api/trip/fleet/trips").RequireAuthorization(PayaniPolicies.Fleet).WithTags("Driver app: trips");

        fleet.MapGet("/", async (DateOnly? date, FleetTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.TripsAsync(date, cancellationToken)))
            .WithSummary("My trips on a day (Sri Lanka date, today when empty), plus any trip still running")
            .Produces<IReadOnlyList<TripListItem>>();
        fleet.MapGet("/{tripId:guid}", async (Guid tripId, FleetTripService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(tripId, cancellationToken)).ToHttpResult())
            .WithSummary("One trip with its stops, times and pickup points")
            .Produces<FleetTripDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        fleet.MapPost("/{tripId:guid}/start", async (Guid tripId, FleetTripService service, CancellationToken cancellationToken) =>
                (await service.StartAsync(tripId, cancellationToken)).ToHttpResult())
            .WithSummary("Start the trip (from 2 hours before departure): sales stop and live tracking begins")
            .Produces<TripListItem>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        fleet.MapPost("/{tripId:guid}/complete", async (Guid tripId, FleetTripService service, CancellationToken cancellationToken) =>
                (await service.CompleteAsync(tripId, cancellationToken)).ToHttpResult())
            .WithSummary("End the trip: bookings are completed and live tracking stops")
            .Produces<TripListItem>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
