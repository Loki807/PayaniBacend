using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Trips;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Catalog;

/// <summary>
/// Prices one passenger's part of a trip for Booking Service. Uses the same fare rules as search, so the price on
/// the search page is the price charged.
/// </summary>
public sealed class SegmentQuoteService(ITripDbContext db, CatalogService catalog, TimeProvider time)
{
    public static readonly Error StopNotOnRoute = Error.BusinessRule("quote.stop_not_on_route", "This trip does not stop there, or does not pick up or drop off there.");

    /// <summary>Quote for boarding at <paramref name="fromStopId"/> and leaving at <paramref name="toStopId"/> (the route's ends when null).</summary>
    public async Task<Result<TripSegmentQuote>> QuoteAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string language, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.AsNoTracking().Include(item => item.Fares).FirstOrDefaultAsync(item => item.Id == tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        var operatorRow = await db.Operators.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == trip.OwnerId, cancellationToken);
        var route = await db.Routes.AsNoTracking().Include(item => item.Stops).FirstAsync(item => item.Id == trip.RouteId, cancellationToken);
        var ordered = route.Stops.OrderBy(stop => stop.Sequence).ToList();
        var from = fromStopId is { } fromId ? ordered.FirstOrDefault(stop => stop.StopId == fromId) : ordered.FirstOrDefault();
        var to = toStopId is { } toId ? ordered.FirstOrDefault(stop => stop.StopId == toId) : ordered.LastOrDefault();
        if (from is null || to is null || !from.AllowsPickup || !to.AllowsDrop || from.Sequence >= to.Sequence)
        {
            return StopNotOnRoute;
        }

        var stops = await db.Stops.AsNoTracking()
            .Include(stop => stop.PickupPoints)
            .Where(stop => stop.Id == from.StopId || stop.Id == to.StopId)
            .ToDictionaryAsync(stop => stop.Id, cancellationToken);
        var layout = await db.SeatLayouts.AsNoTracking().Include(item => item.Seats).FirstAsync(item => item.Id == trip.SeatLayoutId, cancellationToken);
        var fees = await db.BookingFeeRules.AsNoTracking().Where(rule => rule.EffectiveFrom <= trip.ServiceDate).ToListAsync(cancellationToken);
        var policy = await catalog.DefaultPolicyAsync(trip.TripType, cancellationToken);
        var total = ordered.Count == 0 ? route.EstimatedDurationMinutes : ordered.Max(stop => stop.MinutesFromStart);
        var departure = SegmentMath.TimeAtStop(trip.DepartureUtc, trip.ArrivalUtc, from.MinutesFromStart, total);
        var arrival = SegmentMath.TimeAtStop(trip.DepartureUtc, trip.ArrivalUtc, to.MinutesFromStart, total);
        var explicitFare = trip.Fares.FirstOrDefault(fare => fare.FromStopId == from.StopId && fare.ToStopId == to.StopId)?.Price;
        var now = time.GetUtcNow().UtcDateTime;

        return new TripSegmentQuote(
            trip.Id,
            trip.RouteId,
            route.Name,
            trip.OwnerId,
            operatorRow?.BusinessName ?? string.Empty,
            trip.TripType,
            trip.VehicleType,
            trip.IsBookable(now) && departure > now && operatorRow is { IsActive: true },
            ToQuoteStop(stops[from.StopId], language),
            ToQuoteStop(stops[to.StopId], language),
            trip.DepartureUtc,
            departure,
            arrival,
            SegmentMath.Fare(trip.SeatPrice, explicitFare, from.DistanceFromStartKm, to.DistanceFromStartKm, route.DistanceKm),
            CatalogService.FeeFor(fees, trip.TripType),
            trip.Currency,
            trip.TotalSeats,
            layout.Seats
                .Where(seat => seat.IsBookable)
                .OrderBy(seat => seat.Deck).ThenBy(seat => seat.Row).ThenBy(seat => seat.Column)
                .Select(seat => new QuoteSeat(seat.SeatNumber, seat.LadiesOnly))
                .ToList(),
            policy?.Rules.OrderByDescending(rule => rule.MinHoursBeforeDeparture).Select(rule => new QuoteRefundRule(rule.MinHoursBeforeDeparture, rule.RefundPercent)).ToList() ?? []);
    }

    private static QuoteStop ToQuoteStop(Stop stop, string language) =>
        new(
            stop.Id,
            stop.Code,
            stop.NameFor(language),
            stop.PickupPoints
                .Where(point => point.IsActive && !point.IsDeleted)
                .OrderBy(point => point.SortOrder)
                .Select(point => new QuotePoint(point.Id, point.NameFor(language), point.Landmark))
                .ToList());
}
