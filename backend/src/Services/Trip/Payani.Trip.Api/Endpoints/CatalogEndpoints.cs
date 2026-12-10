using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Trips;
using Payani.ServiceDefaults.Http;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Domain;

namespace Payani.Trip.Api.Endpoints;

/// <summary>Public endpoints for the customer web and app (no sign-in needed).</summary>
public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var trip = app.MapGroup("/api/trip").WithTags("Search").AllowAnonymous();

        trip.MapGet("/stops", async (string? search, StopType? type, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListStopsAsync(RequestLanguage.Resolve(http, user, lang), search, type, cancellationToken)))
            .WithSummary("Active stops and airports, for the From and To boxes")
            .Produces<IReadOnlyList<StopResponse>>();

        trip.MapGet("/routes", async (Guid? fromStopId, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListRoutesAsync(RequestLanguage.Resolve(http, user, lang), fromStopId, cancellationToken)))
            .WithSummary("Active routes")
            .Produces<IReadOnlyList<RouteSummary>>();

        trip.MapGet("/routes/{slugOrId}", async (string slugOrId, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                (await service.GetRouteAsync(slugOrId, RequestLanguage.Resolve(http, user, lang), cancellationToken)).ToHttpResult())
            .WithSummary("A route and its stops, by slug (jaffna-to-colombo) or id")
            .Produces<RouteDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        trip.MapGet("/search", async (Guid fromStopId, Guid toStopId, DateOnly date, TripType? tripType, bool? ac, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                (await service.SearchAsync(new TripSearchQuery(fromStopId, toStopId, date, tripType, ac), RequestLanguage.Resolve(http, user, lang), cancellationToken)).ToHttpResult())
            .WithSummary("Trips from one stop to another on a date (Sri Lanka time), including part of a longer route")
            .Produces<IReadOnlyList<TripSearchResult>>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        trip.MapGet("/trips/{tripId:guid}", async (Guid tripId, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                (await service.GetTripAsync(tripId, RequestLanguage.Resolve(http, user, lang), includeUnlisted: false, cancellationToken)).ToHttpResult())
            .WithSummary("Trip detail: stops with times, pickup points, seat layout, fares and cancellation policy")
            .Produces<TripDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        trip.MapGet("/trips/{tripId:guid}/quote", async (Guid tripId, Guid? fromStopId, Guid? toStopId, string? lang, HttpContext http, ICurrentUser user, SegmentQuoteService service, CancellationToken cancellationToken) =>
                (await service.QuoteAsync(tripId, fromStopId, toStopId, RequestLanguage.Resolve(http, user, lang), cancellationToken)).ToHttpResult())
            .WithSummary("Price, sellable seats, pickup and drop points and refund rules for part of a trip (used by Booking Service)")
            .Produces<TripSegmentQuote>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        trip.MapGet("/transfers", async (Guid airportStopId, Guid? destinationStopId, int? passengers, string? lang, HttpContext http, ICurrentUser user, CatalogService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.QuoteTransfersAsync(new TransferQuery(airportStopId, destinationStopId, Math.Max(passengers ?? 1, 1)), RequestLanguage.Resolve(http, user, lang), cancellationToken)))
            .WithTags("Airport transfers")
            .WithSummary("Fixed-price airport transfers from an airport, cheapest first")
            .Produces<IReadOnlyList<TransferOption>>();

        trip.MapGet("/cancellation-policy", async (TripType tripType, CatalogService service, CancellationToken cancellationToken) =>
                (await service.PolicyForAsync(tripType, cancellationToken)).ToHttpResult())
            .WithTags("Trips")
            .WithSummary("Refund rules for a trip type (Payani's default policy)")
            .Produces<CancellationPolicyResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
