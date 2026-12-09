using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Http;
using Payani.Trip.Application.Admin;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Owners;
using Payani.Trip.Application.Scheduling;
using Payani.Trip.Domain;

namespace Payani.Trip.Api.Endpoints;

/// <summary>
/// Admin panel: network (stops, routes, layouts), operations (schedules, trips) and pricing. Support can read;
/// Operations and SuperAdmin change the network and trips; any admin can read prices, Finance and SuperAdmin change them.
/// </summary>
public static class TripAdminEndpoints
{
    public static IEndpointRouteBuilder MapTripAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/trip/admin");
        MapNetwork(admin.MapGroup(string.Empty).WithTags("Admin: network"));
        MapOperations(admin.MapGroup(string.Empty).WithTags("Admin: operations"));
        MapPricing(admin.MapGroup(string.Empty).WithTags("Admin: pricing"));
        return app;
    }

    private static void MapNetwork(RouteGroupBuilder admin)
    {
        // Stops and pickup points
        admin.MapGet("/stops", async (string? search, StopType? type, bool? isActive, NetworkAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListStopsAsync(search, type, isActive, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<IReadOnlyList<AdminStopResponse>>();
        admin.MapGet("/stops/{stopId:guid}", async (Guid stopId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.GetStopAsync(stopId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<AdminStopResponse>();
        admin.MapPost("/stops", async (CreateStopRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateStopAsync(request, cancellationToken)).ToCreatedResult(stop => $"/api/trip/admin/stops/{stop.Id}"))
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        admin.MapPut("/stops/{stopId:guid}", async (Guid stopId, UpdateStopRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdateStopAsync(stopId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>()
            .ProducesValidationProblem();
        admin.MapPost("/stops/{stopId:guid}/activate", async (Guid stopId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.SetStopActiveAsync(stopId, true, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>();
        admin.MapPost("/stops/{stopId:guid}/deactivate", async (Guid stopId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.SetStopActiveAsync(stopId, false, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/stops/{stopId:guid}/pickup-points", async (Guid stopId, PickupPointRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.AddPickupPointAsync(stopId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>()
            .ProducesValidationProblem();
        admin.MapPut("/stops/{stopId:guid}/pickup-points/{pickupPointId:guid}", async (Guid stopId, Guid pickupPointId, PickupPointRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdatePickupPointAsync(stopId, pickupPointId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminStopResponse>()
            .ProducesValidationProblem();

        // Routes
        admin.MapGet("/routes", async (string? search, bool? isActive, NetworkAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListRoutesAsync(search, isActive, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<IReadOnlyList<AdminRouteListItem>>();
        admin.MapGet("/routes/{routeId:guid}", async (Guid routeId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.GetRouteAsync(routeId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<RouteDetail>();
        admin.MapPost("/routes", async (CreateRouteRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateRouteAsync(request, cancellationToken)).ToCreatedResult(route => $"/api/trip/admin/routes/{route.Route.Id}"))
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Create a route with its stops in travel order (first = origin, last = destination)")
            .Produces<RouteDetail>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        admin.MapPut("/routes/{routeId:guid}", async (Guid routeId, UpdateRouteRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.UpdateRouteAsync(routeId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<RouteDetail>();
        admin.MapPut("/routes/{routeId:guid}/stops", async (Guid routeId, ReplaceRouteStopsRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.ReplaceStopsAsync(routeId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Replace the route's stops")
            .Produces<RouteDetail>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/routes/{routeId:guid}/activate", async (Guid routeId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.SetRouteActiveAsync(routeId, true, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<RouteDetail>();
        admin.MapPost("/routes/{routeId:guid}/deactivate", async (Guid routeId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.SetRouteActiveAsync(routeId, false, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<RouteDetail>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Seat layouts
        admin.MapGet("/seat-layouts", async (NetworkAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListLayoutsAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<IReadOnlyList<SeatLayoutResponse>>();
        admin.MapGet("/seat-layouts/{layoutId:guid}", async (Guid layoutId, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.GetLayoutAsync(layoutId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<SeatLayoutResponse>();
        admin.MapPost("/seat-layouts", async (CreateSeatLayoutRequest request, NetworkAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateLayoutAsync(request, cancellationToken)).ToCreatedResult(layout => $"/api/trip/admin/seat-layouts/{layout.Id}"))
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<SeatLayoutResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();
    }

    private static void MapOperations(RouteGroupBuilder admin)
    {
        admin.MapGet("/summary", async (OperationsAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SummaryAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .WithSummary("Counts for the dashboard")
            .Produces<TripAdminSummary>();
        admin.MapGet("/operators", async (bool? isActive, OperationsAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListOperatorsAsync(isActive, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<IReadOnlyList<OperatorResponse>>();

        admin.MapGet("/schedules", async (Guid? ownerId, Guid? routeId, bool? isActive, int? page, int? pageSize, OperationsAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListSchedulesAsync(new ScheduleListQuery(ownerId, routeId, isActive, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<ScheduleResponse>>();
        admin.MapPost("/schedules/{scheduleId:guid}/deactivate", async (Guid scheduleId, OperationsAdminService service, CancellationToken cancellationToken) =>
                (await service.DeactivateScheduleAsync(scheduleId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<ScheduleResponse>();

        admin.MapGet("/trips", async (DateOnly? fromDate, DateOnly? toDate, TripStatus? status, Guid? routeId, Guid? ownerId, Guid? scheduleId, int? page, int? pageSize, OperationsAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListTripsAsync(new TripListQuery(fromDate, toDate, status, routeId, ownerId, scheduleId, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<TripListItem>>();
        admin.MapGet("/trips/{tripId:guid}", async (Guid tripId, OperationsAdminService service, CancellationToken cancellationToken) =>
                (await service.GetTripAsync(tripId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<TripDetail>();
        admin.MapPost("/trips/{tripId:guid}/cancel", async (Guid tripId, ReasonRequest request, OperationsAdminService service, CancellationToken cancellationToken) =>
                (await service.CancelTripAsync(tripId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Cancel a trip (passengers are told and refunded in full)")
            .Produces<TripListItem>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/trips/generate", async (GenerateTripsRequest request, TripGenerationService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.GenerateAsync(request, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Generate trips now (the nightly job does this for the next 30 days)")
            .Produces<GenerateTripsResult>();

        admin.MapGet("/transfer-rates", async (Guid? airportStopId, Guid? ownerId, OperationsAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListTransferRatesAsync(airportStopId, ownerId, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<IReadOnlyList<TransferRateResponse>>();
        admin.MapPost("/transfer-rates/{rateId:guid}/activate", async (Guid rateId, OperationsAdminService service, CancellationToken cancellationToken) =>
                (await service.SetTransferActiveAsync(rateId, true, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<TransferRateResponse>();
        admin.MapPost("/transfer-rates/{rateId:guid}/deactivate", async (Guid rateId, OperationsAdminService service, CancellationToken cancellationToken) =>
                (await service.SetTransferActiveAsync(rateId, false, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<TransferRateResponse>();
    }

    private static void MapPricing(RouteGroupBuilder admin)
    {
        admin.MapGet("/pricing-rules", async (bool? isActive, CommercialAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListPricingRulesAsync(isActive, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<IReadOnlyList<PricingRuleResponse>>();
        admin.MapPost("/pricing-rules", async (CreatePricingRuleRequest request, CommercialAdminService service, CancellationToken cancellationToken) =>
                (await service.CreatePricingRuleAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .WithSummary("Seasonal price change, applied to trips generated from now on")
            .Produces<PricingRuleResponse>()
            .ProducesValidationProblem();
        admin.MapPost("/pricing-rules/{ruleId:guid}/deactivate", async (Guid ruleId, CommercialAdminService service, CancellationToken cancellationToken) =>
                (await service.DeactivatePricingRuleAsync(ruleId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<PricingRuleResponse>();

        admin.MapGet("/booking-fees", async (CommercialAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListBookingFeesAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<IReadOnlyList<BookingFeeResponse>>();
        admin.MapPost("/booking-fees", async (CreateBookingFeeRequest request, CommercialAdminService service, CancellationToken cancellationToken) =>
                (await service.CreateBookingFeeAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<BookingFeeResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict);

        admin.MapGet("/cancellation-policies", async (CommercialAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListPoliciesAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Admin)
            .Produces<IReadOnlyList<CancellationPolicyResponse>>();
        admin.MapPost("/cancellation-policies", async (CreateCancellationPolicyRequest request, CommercialAdminService service, CancellationToken cancellationToken) =>
                (await service.CreatePolicyAsync(request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<CancellationPolicyResponse>()
            .ProducesValidationProblem();
        admin.MapPost("/cancellation-policies/{policyId:guid}/make-default", async (Guid policyId, CommercialAdminService service, CancellationToken cancellationToken) =>
                (await service.MakeDefaultPolicyAsync(policyId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Finance)
            .Produces<CancellationPolicyResponse>();
    }
}
