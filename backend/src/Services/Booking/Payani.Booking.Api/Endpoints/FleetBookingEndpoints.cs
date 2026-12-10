using Payani.Booking.Application.Fleet;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;

namespace Payani.Booking.Api.Endpoints;

/// <summary>Boarding in the driver app, for owners and their drivers.</summary>
public static class FleetBookingEndpoints
{
    public static IEndpointRouteBuilder MapFleetBookingEndpoints(this IEndpointRouteBuilder app)
    {
        var fleet = app.MapGroup("/api/booking/fleet").RequireAuthorization(PayaniPolicies.Fleet).WithTags("Driver app: boarding");

        fleet.MapGet("/trips/{tripId:guid}/passengers", async (Guid tripId, FleetBookingService service, CancellationToken cancellationToken) =>
                (await service.ManifestAsync(tripId, cancellationToken)).ToHttpResult())
            .WithSummary("Passenger list of a trip or hire job, with boarding counts and cash to collect")
            .Produces<TripManifest>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        fleet.MapPost("/trips/{tripId:guid}/scan", async (Guid tripId, ScanTicketRequest request, FleetBookingService service, CancellationToken cancellationToken) =>
                (await service.ScanAsync(tripId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Check a QR e-ticket and board its passenger")
            .Produces<ScanResult>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        fleet.MapPost("/passengers/{passengerId:guid}/board", async (Guid passengerId, FleetBookingService service, CancellationToken cancellationToken) =>
                (await service.BoardAsync(passengerId, cancellationToken)).ToHttpResult())
            .WithSummary("Board a passenger without scanning")
            .Produces<ManifestPassenger>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        fleet.MapPost("/passengers/{passengerId:guid}/no-show", async (Guid passengerId, FleetBookingService service, CancellationToken cancellationToken) =>
                (await service.NoShowAsync(passengerId, cancellationToken)).ToHttpResult())
            .WithSummary("Mark a passenger who did not turn up")
            .Produces<ManifestPassenger>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        fleet.MapPost("/bookings/{bookingId:guid}/cash-collected", async (Guid bookingId, FleetBookingService service, CancellationToken cancellationToken) =>
                (await service.CashCollectedAsync(bookingId, cancellationToken)).ToHttpResult())
            .WithSummary("Record the cash the driver took for a cash-to-driver booking")
            .Produces<TripManifest>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
