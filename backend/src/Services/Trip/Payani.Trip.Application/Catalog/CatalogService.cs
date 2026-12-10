using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Catalog;

/// <summary>
/// Public reads for the customer web and app: stops, routes, trip search (including part of a route), trip detail
/// with seat layout and pickup points, and airport transfer prices. Only trips of active operators are shown.
/// </summary>
public sealed class CatalogService(ITripDbContext db, TimeProvider time)
{
    public async Task<IReadOnlyList<StopResponse>> ListStopsAsync(string language, string? search, StopType? type, CancellationToken cancellationToken)
    {
        var query = db.Stops.AsNoTracking().Where(stop => stop.IsActive);
        if (type is { } stopType)
        {
            query = query.Where(stop => stop.StopType == stopType);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(stop => stop.NameEn.Contains(term) || stop.NameTa.Contains(term) || stop.NameSi.Contains(term) || stop.Code.Contains(term) || stop.District.Contains(term));
        }

        var stops = await query.OrderBy(stop => stop.NameEn).ToListAsync(cancellationToken);
        return stops.Select(stop => ToResponse(stop, language)).ToList();
    }

    public async Task<IReadOnlyList<RouteSummary>> ListRoutesAsync(string language, Guid? fromStopId, CancellationToken cancellationToken)
    {
        var routes = await db.Routes.AsNoTracking()
            .Where(route => route.IsActive && (fromStopId == null || route.FromStopId == fromStopId))
            .OrderBy(route => route.Name)
            .ToListAsync(cancellationToken);
        var stops = await StopNamesAsync(routes.SelectMany(route => new[] { route.FromStopId, route.ToStopId }), language, cancellationToken);
        return routes.Select(route => ToSummary(route, stops)).ToList();
    }

    public async Task<Result<RouteDetail>> GetRouteAsync(string slugOrId, string language, CancellationToken cancellationToken)
    {
        var query = db.Routes.AsNoTracking().Include(route => route.Stops).Where(route => route.IsActive);
        var route = Guid.TryParse(slugOrId, out var id)
            ? await query.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            : await query.FirstOrDefaultAsync(item => item.Slug == slugOrId.ToLowerInvariant(), cancellationToken);
        if (route is null)
        {
            return TripErrors.RouteNotFound;
        }

        return await ToDetailAsync(route, language, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<TripSearchResult>>> SearchAsync(TripSearchQuery query, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.FromStopId == query.ToStopId)
        {
            return TripErrors.SameStops;
        }

        var boarding = await db.RouteStops.AsNoTracking()
            .Where(stop => stop.StopId == query.FromStopId && stop.AllowsPickup)
            .ToListAsync(cancellationToken);
        var alighting = await db.RouteStops.AsNoTracking()
            .Where(stop => stop.StopId == query.ToStopId && stop.AllowsDrop)
            .ToListAsync(cancellationToken);
        var legs = boarding
            .Join(alighting, start => start.RouteId, end => end.RouteId, (start, end) => (From: start, To: end))
            .Where(leg => leg.From.Sequence < leg.To.Sequence)
            .ToDictionary(leg => leg.From.RouteId);
        if (legs.Count == 0)
        {
            return Array.Empty<TripSearchResult>();
        }

        var routeIds = legs.Keys.ToList();
        var routes = await db.Routes.AsNoTracking()
            .Where(route => routeIds.Contains(route.Id) && route.IsActive)
            .ToDictionaryAsync(route => route.Id, cancellationToken);
        var routeMinutes = await RouteMinutesAsync(routes.Keys, cancellationToken);
        var activeRouteIds = routes.Keys.ToList();

        // A night bus that leaves the origin the evening before can reach this stop after midnight, so look at
        // trips of the day before too and keep those whose time at the passenger's stop is on the asked date.
        var earliestServiceDate = query.Date.AddDays(-1);
        var activeOperators = db.Operators.Where(item => item.IsActive).Select(item => item.OwnerId);
        var tripQuery = db.Trips.AsNoTracking()
            .Include(trip => trip.Fares)
            .Where(trip => activeRouteIds.Contains(trip.RouteId)
                && trip.ServiceDate >= earliestServiceDate
                && trip.ServiceDate <= query.Date
                && trip.Status == TripStatus.Scheduled
                && activeOperators.Contains(trip.OwnerId));
        if (query.TripType is { } tripType)
        {
            tripQuery = tripQuery.Where(trip => trip.TripType == tripType);
        }

        if (query.AirConditioned is { } airConditioned)
        {
            tripQuery = tripQuery.Where(trip => trip.HasAirConditioning == airConditioned);
        }

        var trips = await tripQuery.ToListAsync(cancellationToken);
        var operators = await OperatorNamesAsync(trips.Select(trip => trip.OwnerId), cancellationToken);
        var stops = await StopNamesAsync([query.FromStopId, query.ToStopId], language, cancellationToken);
        var fees = await db.BookingFeeRules.AsNoTracking().Where(rule => rule.EffectiveFrom <= query.Date).ToListAsync(cancellationToken);
        var now = time.GetUtcNow().UtcDateTime;

        var results = new List<TripSearchResult>();
        foreach (var trip in trips)
        {
            var (from, to) = legs[trip.RouteId];
            var route = routes[trip.RouteId];
            var total = routeMinutes.GetValueOrDefault(trip.RouteId, route.EstimatedDurationMinutes);
            var departure = SegmentMath.TimeAtStop(trip.DepartureUtc, trip.ArrivalUtc, from.MinutesFromStart, total);
            var arrival = SegmentMath.TimeAtStop(trip.DepartureUtc, trip.ArrivalUtc, to.MinutesFromStart, total);
            var departureLocal = SriLankaTime.ToLocalOffset(departure);
            if (departure <= now || DateOnly.FromDateTime(departureLocal.DateTime) != query.Date)
            {
                continue;
            }

            var explicitFare = trip.Fares.FirstOrDefault(fare => fare.FromStopId == query.FromStopId && fare.ToStopId == query.ToStopId)?.Price;
            results.Add(new TripSearchResult(
                trip.Id,
                trip.RouteId,
                route.Name,
                trip.OwnerId,
                operators.GetValueOrDefault(trip.OwnerId, string.Empty),
                trip.TripType,
                trip.VehicleType,
                trip.HasAirConditioning,
                stops[query.FromStopId],
                stops[query.ToStopId],
                departure,
                arrival,
                departureLocal,
                SriLankaTime.ToLocalOffset(arrival),
                (int)(arrival - departure).TotalMinutes,
                SegmentMath.Fare(trip.SeatPrice, explicitFare, from.DistanceFromStartKm, to.DistanceFromStartKm, route.DistanceKm),
                FeeFor(fees, trip.TripType),
                trip.Currency,
                trip.TotalSeats));
        }

        return results.OrderBy(result => result.DepartureUtc).ToList();
    }

    public async Task<Result<TripDetail>> GetTripAsync(Guid tripId, string language, bool includeUnlisted, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.AsNoTracking().Include(item => item.Fares).FirstOrDefaultAsync(item => item.Id == tripId, cancellationToken);
        if (trip is null)
        {
            return TripErrors.TripNotFound;
        }

        var operatorRow = await db.Operators.AsNoTracking().FirstOrDefaultAsync(item => item.OwnerId == trip.OwnerId, cancellationToken);
        if (!includeUnlisted && operatorRow is not { IsActive: true })
        {
            return TripErrors.TripNotFound;
        }

        var route = await db.Routes.AsNoTracking().Include(item => item.Stops).FirstAsync(item => item.Id == trip.RouteId, cancellationToken);
        var stopIds = route.Stops.Select(stop => stop.StopId).ToList();
        var stops = await db.Stops.AsNoTracking()
            .Include(stop => stop.PickupPoints)
            .Where(stop => stopIds.Contains(stop.Id))
            .ToDictionaryAsync(stop => stop.Id, cancellationToken);
        var layout = await db.SeatLayouts.AsNoTracking().Include(item => item.Seats).FirstAsync(item => item.Id == trip.SeatLayoutId, cancellationToken);
        var vehicle = await db.FleetVehicles.AsNoTracking().FirstOrDefaultAsync(item => item.VehicleId == trip.VehicleId, cancellationToken);
        var fees = await db.BookingFeeRules.AsNoTracking().Where(rule => rule.EffectiveFrom <= trip.ServiceDate).ToListAsync(cancellationToken);
        var policy = await DefaultPolicyAsync(trip.TripType, cancellationToken);
        var total = route.Stops.Count == 0 ? route.EstimatedDurationMinutes : route.Stops.Max(stop => stop.MinutesFromStart);

        var tripStops = route.Stops.Select(routeStop =>
        {
            var stop = stops[routeStop.StopId];
            var at = SegmentMath.TimeAtStop(trip.DepartureUtc, trip.ArrivalUtc, routeStop.MinutesFromStart, total);
            var points = stop.PickupPoints
                .Where(point => point.IsActive && !point.IsDeleted)
                .OrderBy(point => point.SortOrder)
                .Select(point => new PickupPointResponse(point.Id, point.NameFor(language), point.Landmark, point.Latitude, point.Longitude))
                .ToList();
            return new TripStopResponse(routeStop.Sequence, new StopRef(stop.Id, stop.Code, stop.NameFor(language)), at, SriLankaTime.ToLocalOffset(at), routeStop.AllowsPickup, routeStop.AllowsDrop, points);
        }).ToList();

        return new TripDetail(
            trip.Id,
            trip.RouteId,
            route.Name,
            trip.OwnerId,
            operatorRow?.BusinessName ?? string.Empty,
            trip.TripType,
            trip.VehicleType,
            vehicle?.RegistrationNumber,
            trip.HasAirConditioning,
            trip.Status,
            trip.IsBookable(time.GetUtcNow().UtcDateTime) && operatorRow is { IsActive: true },
            trip.DepartureUtc,
            trip.ArrivalUtc,
            trip.SeatPrice,
            FeeFor(fees, trip.TripType),
            trip.Currency,
            trip.TotalSeats,
            trip.Notes,
            tripStops,
            trip.Fares.Select(fare => new FareResponse(fare.FromStopId, fare.ToStopId, fare.Price)).ToList(),
            ToResponse(layout),
            policy is null ? null : ToResponse(policy));
    }

    public async Task<IReadOnlyList<TransferOption>> QuoteTransfersAsync(TransferQuery query, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var activeOperators = db.Operators.Where(item => item.IsActive).Select(item => item.OwnerId);
        var rates = await db.TransferRates.AsNoTracking()
            .Where(rate => rate.IsActive
                && rate.AirportStopId == query.AirportStopId
                && rate.MaxPassengers >= query.Passengers
                && (query.DestinationStopId == null || rate.DestinationStopId == query.DestinationStopId)
                && activeOperators.Contains(rate.OwnerId))
            .OrderBy(rate => rate.Price)
            .ToListAsync(cancellationToken);
        if (rates.Count == 0)
        {
            return [];
        }

        var operators = await OperatorNamesAsync(rates.Select(rate => rate.OwnerId), cancellationToken);
        var stops = await StopNamesAsync([query.AirportStopId], language, cancellationToken);
        return rates.Select(rate => new TransferOption(
                rate.Id,
                rate.OwnerId,
                operators.GetValueOrDefault(rate.OwnerId, string.Empty),
                stops[rate.AirportStopId],
                rate.DestinationStopId,
                rate.Destination,
                rate.VehicleType,
                rate.MaxPassengers,
                rate.HasAirConditioning,
                rate.Price,
                Money.Lkr))
            .ToList();
    }

    /// <summary>The refund rules that apply to a trip type, for example to a private hire booked from a quote.</summary>
    public async Task<Result<CancellationPolicyResponse>> PolicyForAsync(TripType tripType, CancellationToken cancellationToken)
    {
        var policy = await DefaultPolicyAsync(tripType, cancellationToken);
        return policy is null ? TripErrors.PolicyNotFound : ToResponse(policy);
    }

    // ---------------- helpers shared with the owner and admin services ----------------

    internal async Task<CancellationPolicy?> DefaultPolicyAsync(TripType tripType, CancellationToken cancellationToken)
    {
        var policies = await db.CancellationPolicies.AsNoTracking()
            .Include(policy => policy.Rules)
            .Where(policy => policy.IsDefault && (policy.TripType == tripType || policy.TripType == null))
            .ToListAsync(cancellationToken);
        return policies.FirstOrDefault(policy => policy.TripType == tripType) ?? policies.FirstOrDefault();
    }

    internal static decimal FeeFor(IReadOnlyCollection<BookingFeeRule> rules, TripType tripType)
    {
        var specific = rules.Where(rule => rule.TripType == tripType).MaxBy(rule => rule.EffectiveFrom);
        return (specific ?? rules.Where(rule => rule.TripType == null).MaxBy(rule => rule.EffectiveFrom))?.FeePerSeat ?? 0m;
    }

    internal async Task<RouteDetail> ToDetailAsync(Route route, string language, CancellationToken cancellationToken)
    {
        var stops = await StopNamesAsync(route.Stops.Select(stop => stop.StopId).Append(route.FromStopId).Append(route.ToStopId), language, cancellationToken);
        return new RouteDetail(
            ToSummary(route, stops),
            route.Stops.Select(stop => new RouteStopResponse(stop.Sequence, stops[stop.StopId], stop.MinutesFromStart, stop.DistanceFromStartKm, stop.AllowsPickup, stop.AllowsDrop)).ToList());
    }

    internal async Task<Dictionary<Guid, StopRef>> StopNamesAsync(IEnumerable<Guid> stopIds, string language, CancellationToken cancellationToken)
    {
        var ids = stopIds.Distinct().ToList();
        var stops = await db.Stops.AsNoTracking().IgnoreQueryFilters().Where(stop => ids.Contains(stop.Id)).ToListAsync(cancellationToken);
        return stops.ToDictionary(stop => stop.Id, stop => new StopRef(stop.Id, stop.Code, stop.NameFor(language)));
    }

    internal async Task<Dictionary<Guid, string>> OperatorNamesAsync(IEnumerable<Guid> ownerIds, CancellationToken cancellationToken)
    {
        var ids = ownerIds.Distinct().ToList();
        return await db.Operators.AsNoTracking()
            .Where(item => ids.Contains(item.OwnerId))
            .ToDictionaryAsync(item => item.OwnerId, item => item.BusinessName, cancellationToken);
    }

    internal async Task<Dictionary<Guid, int>> RouteMinutesAsync(IEnumerable<Guid> routeIds, CancellationToken cancellationToken)
    {
        var ids = routeIds.Distinct().ToList();
        return await db.RouteStops.AsNoTracking()
            .Where(stop => ids.Contains(stop.RouteId))
            .GroupBy(stop => stop.RouteId)
            .Select(group => new { RouteId = group.Key, Minutes = group.Max(stop => stop.MinutesFromStart) })
            .ToDictionaryAsync(item => item.RouteId, item => item.Minutes, cancellationToken);
    }

    internal static RouteSummary ToSummary(Route route, IReadOnlyDictionary<Guid, StopRef> stops) =>
        new(route.Id, route.Code, route.Slug, route.Name, stops[route.FromStopId], stops[route.ToStopId], route.DistanceKm, route.EstimatedDurationMinutes);

    internal static StopResponse ToResponse(Stop stop, string language) =>
        new(stop.Id, stop.Code, stop.NameFor(language), stop.District, stop.StopType, stop.Latitude, stop.Longitude, stop.AirportCode);

    internal static SeatLayoutResponse ToResponse(SeatLayout layout) =>
        new(
            layout.Id,
            layout.Name,
            layout.VehicleType,
            layout.Rows,
            layout.Columns,
            layout.Decks,
            layout.SeatCount,
            layout.Seats
                .OrderBy(seat => seat.Deck).ThenBy(seat => seat.Row).ThenBy(seat => seat.Column)
                .Select(seat => new SeatCellResponse(seat.SeatNumber, seat.Deck, seat.Row, seat.Column, seat.SeatType, seat.IsWindow, seat.IsBookable, seat.LadiesOnly))
                .ToList());

    internal static CancellationPolicyResponse ToResponse(CancellationPolicy policy) =>
        new(policy.Id, policy.Name, policy.TripType, policy.IsDefault, policy.Rules.Select(rule => new PolicyRuleResponse(rule.MinHoursBeforeDeparture, rule.RefundPercent)).ToList());
}
