using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Owners;
using Payani.Trip.Domain;

namespace Payani.Trip.Api.Endpoints;

/// <summary>Owner dashboard: schedules, trips and airport transfer rates. Every call is limited to the caller's owner id.</summary>
public static class OwnerTripEndpoints
{
    public static IEndpointRouteBuilder MapOwnerTripEndpoints(this IEndpointRouteBuilder app)
    {
        var owner = app.MapGroup("/api/trip/owner").RequireAuthorization(PayaniPolicies.Owner);

        owner.MapGet("/fleet", async (OwnerTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.FleetAsync(cancellationToken)))
            .WithTags("Owner: schedules")
            .WithSummary("My approved vehicles and drivers, as Trip Service knows them")
            .Produces<OwnerFleetResponse>();
        owner.MapGet("/seat-layouts", async (OwnerTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SeatLayoutsAsync(cancellationToken)))
            .WithTags("Owner: schedules")
            .Produces<IReadOnlyList<SeatLayoutResponse>>();

        // Schedules
        var schedules = owner.MapGroup("/schedules").WithTags("Owner: schedules");
        schedules.MapGet("/", async (Guid? routeId, bool? isActive, int? page, int? pageSize, OwnerTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListSchedulesAsync(routeId, isActive, page ?? 1, pageSize ?? PageRequest.DefaultPageSize, cancellationToken)))
            .Produces<PagedResult<ScheduleResponse>>();
        schedules.MapGet("/{scheduleId:guid}", async (Guid scheduleId, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.GetScheduleAsync(scheduleId, cancellationToken)).ToHttpResult())
            .Produces<ScheduleResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        schedules.MapPost("/", async (CreateScheduleRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.CreateScheduleAsync(request, cancellationToken)).ToCreatedResult(schedule => $"/api/trip/owner/schedules/{schedule.Id}"))
            .WithSummary("Add a regular departure (trips are generated every night for the next 30 days)")
            .Produces<ScheduleResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        schedules.MapPut("/{scheduleId:guid}", async (Guid scheduleId, UpdateScheduleRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.UpdateScheduleAsync(scheduleId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Change time, days or price for trips generated from now on")
            .Produces<ScheduleResponse>()
            .ProducesValidationProblem();
        schedules.MapPost("/{scheduleId:guid}/deactivate", async (Guid scheduleId, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.DeactivateScheduleAsync(scheduleId, cancellationToken)).ToHttpResult())
            .Produces<ScheduleResponse>();

        // Trips
        var trips = owner.MapGroup("/trips").WithTags("Owner: trips");
        trips.MapGet("/", async (DateOnly? fromDate, DateOnly? toDate, TripStatus? status, Guid? routeId, Guid? scheduleId, int? page, int? pageSize, OwnerTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListTripsAsync(new TripListQuery(fromDate, toDate, status, routeId, null, scheduleId, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .Produces<PagedResult<TripListItem>>();
        trips.MapGet("/{tripId:guid}", async (Guid tripId, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.GetTripAsync(tripId, cancellationToken)).ToHttpResult())
            .Produces<TripDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        trips.MapPost("/{tripId:guid}/price", async (Guid tripId, ChangePriceRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.ChangePriceAsync(tripId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Change the full-route seat price of one trip")
            .Produces<TripListItem>();
        trips.MapPost("/{tripId:guid}/fares", async (Guid tripId, SetFareRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.SetFareAsync(tripId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Set the price for part of the route (otherwise it is shared by distance)")
            .Produces<TripListItem>();
        trips.MapPost("/{tripId:guid}/driver", async (Guid tripId, AssignDriverRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.AssignDriverAsync(tripId, request, cancellationToken)).ToHttpResult())
            .Produces<TripListItem>();
        trips.MapPost("/{tripId:guid}/cancel", async (Guid tripId, ReasonRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.CancelTripAsync(tripId, request, cancellationToken)).ToHttpResult())
            .WithSummary("Cancel a trip; every passenger is told and refunded in full")
            .Produces<TripListItem>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Airport transfer rates
        var transfers = owner.MapGroup("/transfer-rates").WithTags("Owner: airport transfers");
        transfers.MapGet("/", async (OwnerTripService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListTransferRatesAsync(cancellationToken)))
            .Produces<IReadOnlyList<TransferRateResponse>>();
        transfers.MapPost("/", async (CreateTransferRateRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.CreateTransferRateAsync(request, cancellationToken)).ToCreatedResult(rate => $"/api/trip/owner/transfer-rates/{rate.Id}"))
            .Produces<TransferRateResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();
        transfers.MapPost("/{rateId:guid}/price", async (Guid rateId, ChangePriceRequest request, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.ChangeTransferPriceAsync(rateId, request, cancellationToken)).ToHttpResult())
            .Produces<TransferRateResponse>();
        transfers.MapPost("/{rateId:guid}/activate", async (Guid rateId, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.SetTransferActiveAsync(rateId, true, cancellationToken)).ToHttpResult())
            .Produces<TransferRateResponse>();
        transfers.MapPost("/{rateId:guid}/deactivate", async (Guid rateId, OwnerTripService service, CancellationToken cancellationToken) =>
                (await service.SetTransferActiveAsync(rateId, false, cancellationToken)).ToHttpResult())
            .Produces<TransferRateResponse>();

        return app;
    }
}
