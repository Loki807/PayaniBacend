using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Trip.Application.Admin;

/// <summary>Admin management of the network: stops, pickup points, routes and seat layouts.</summary>
public sealed partial class NetworkAdminService(
    ITripDbContext db,
    CatalogService catalog,
    IValidator<CreateStopRequest> createStopValidator,
    IValidator<UpdateStopRequest> updateStopValidator,
    IValidator<PickupPointRequest> pickupValidator,
    IValidator<CreateRouteRequest> createRouteValidator,
    IValidator<UpdateRouteRequest> updateRouteValidator,
    IValidator<ReplaceRouteStopsRequest> replaceStopsValidator,
    IValidator<CreateSeatLayoutRequest> layoutValidator)
{
    // ---------------- Stops ----------------

    public async Task<IReadOnlyList<AdminStopResponse>> ListStopsAsync(string? search, StopType? type, bool? isActive, CancellationToken cancellationToken)
    {
        var query = db.Stops.AsNoTracking().Include(stop => stop.PickupPoints).AsQueryable();
        if (type is { } stopType)
        {
            query = query.Where(stop => stop.StopType == stopType);
        }

        if (isActive is { } active)
        {
            query = query.Where(stop => stop.IsActive == active);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(stop => stop.NameEn.Contains(term) || stop.NameTa.Contains(term) || stop.NameSi.Contains(term) || stop.Code.Contains(term) || stop.District.Contains(term));
        }

        var stops = await query.OrderBy(stop => stop.NameEn).ToListAsync(cancellationToken);
        return stops.Select(ToResponse).ToList();
    }

    public async Task<Result<AdminStopResponse>> GetStopAsync(Guid stopId, CancellationToken cancellationToken)
    {
        var stop = await db.Stops.AsNoTracking().Include(item => item.PickupPoints).FirstOrDefaultAsync(item => item.Id == stopId, cancellationToken);
        return stop is null ? TripErrors.StopNotFound : ToResponse(stop);
    }

    public async Task<Result<AdminStopResponse>> CreateStopAsync(CreateStopRequest request, CancellationToken cancellationToken)
    {
        if (await createStopValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var code = request.Code.Trim().ToUpperInvariant();
        if (await db.Stops.IgnoreQueryFilters().AnyAsync(stop => stop.Code == code, cancellationToken))
        {
            return TripErrors.StopCodeTaken;
        }

        var stop = new Stop(
            Guid.NewGuid(),
            code,
            new LocalizedName(request.Name.En.Trim(), request.Name.Ta.Trim(), request.Name.Si.Trim()),
            request.District.Trim(),
            request.StopType,
            request.Latitude,
            request.Longitude,
            string.IsNullOrWhiteSpace(request.AirportCode) ? null : request.AirportCode.Trim().ToUpperInvariant());
        db.Stops.Add(stop);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(stop);
    }

    public async Task<Result<AdminStopResponse>> UpdateStopAsync(Guid stopId, UpdateStopRequest request, CancellationToken cancellationToken)
    {
        if (await updateStopValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var stop = await db.Stops.Include(item => item.PickupPoints).FirstOrDefaultAsync(item => item.Id == stopId, cancellationToken);
        if (stop is null)
        {
            return TripErrors.StopNotFound;
        }

        stop.Update(new LocalizedName(request.Name.En.Trim(), request.Name.Ta.Trim(), request.Name.Si.Trim()), request.District, request.StopType, request.Latitude, request.Longitude, request.AirportCode);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(stop);
    }

    public async Task<Result<AdminStopResponse>> SetStopActiveAsync(Guid stopId, bool isActive, CancellationToken cancellationToken)
    {
        var stop = await db.Stops.Include(item => item.PickupPoints).FirstOrDefaultAsync(item => item.Id == stopId, cancellationToken);
        if (stop is null)
        {
            return TripErrors.StopNotFound;
        }

        if (!isActive && await db.RouteStops.AnyAsync(routeStop => routeStop.StopId == stopId && db.Routes.Any(route => route.Id == routeStop.RouteId && route.IsActive), cancellationToken))
        {
            return Error.BusinessRule("stop.in_use", "This stop is on an active route. Change or deactivate the route first.");
        }

        if (isActive)
        {
            stop.Activate();
        }
        else
        {
            stop.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(stop);
    }

    public async Task<Result<AdminStopResponse>> AddPickupPointAsync(Guid stopId, PickupPointRequest request, CancellationToken cancellationToken)
    {
        if (await pickupValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var stop = await db.Stops.Include(item => item.PickupPoints).FirstOrDefaultAsync(item => item.Id == stopId, cancellationToken);
        if (stop is null)
        {
            return TripErrors.StopNotFound;
        }

        var point = stop.AddPickupPoint(new LocalizedName(request.Name.En.Trim(), request.Name.Ta.Trim(), request.Name.Si.Trim()), request.Landmark?.Trim(), request.Latitude, request.Longitude);
        db.PickupPoints.Add(point);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(stop);
    }

    public async Task<Result<AdminStopResponse>> UpdatePickupPointAsync(Guid stopId, Guid pickupPointId, PickupPointRequest request, CancellationToken cancellationToken)
    {
        if (await pickupValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var stop = await db.Stops.Include(item => item.PickupPoints).FirstOrDefaultAsync(item => item.Id == stopId, cancellationToken);
        if (stop is null)
        {
            return TripErrors.StopNotFound;
        }

        if (stop.PickupPoints.All(point => point.Id != pickupPointId))
        {
            return TripErrors.PickupPointNotFound;
        }

        stop.UpdatePickupPoint(pickupPointId, new LocalizedName(request.Name.En.Trim(), request.Name.Ta.Trim(), request.Name.Si.Trim()), request.Landmark?.Trim(), request.Latitude, request.Longitude, request.IsActive);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(stop);
    }

    // ---------------- Routes ----------------

    public async Task<IReadOnlyList<AdminRouteListItem>> ListRoutesAsync(string? search, bool? isActive, CancellationToken cancellationToken)
    {
        var query = db.Routes.AsNoTracking();
        if (isActive is { } active)
        {
            query = query.Where(route => route.IsActive == active);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(route => route.Name.Contains(term) || route.Code.Contains(term) || route.Slug.Contains(term));
        }

        var routes = await query
            .OrderBy(route => route.Name)
            .Select(route => new
            {
                Route = route,
                StopCount = db.RouteStops.Count(stop => stop.RouteId == route.Id),
                Schedules = db.Schedules.Count(schedule => schedule.RouteId == route.Id && schedule.IsActive),
            })
            .ToListAsync(cancellationToken);
        var stops = await catalog.StopNamesAsync(routes.SelectMany(item => new[] { item.Route.FromStopId, item.Route.ToStopId }), "en", cancellationToken);
        return routes.Select(item => new AdminRouteListItem(
                item.Route.Id,
                item.Route.Code,
                item.Route.Slug,
                item.Route.Name,
                item.Route.FromStopId,
                stops[item.Route.FromStopId].Name,
                item.Route.ToStopId,
                stops[item.Route.ToStopId].Name,
                item.Route.DistanceKm,
                item.Route.EstimatedDurationMinutes,
                item.StopCount,
                item.Schedules,
                item.Route.IsActive))
            .ToList();
    }

    public async Task<Result<RouteDetail>> GetRouteAsync(Guid routeId, CancellationToken cancellationToken)
    {
        var route = await db.Routes.AsNoTracking().Include(item => item.Stops).FirstOrDefaultAsync(item => item.Id == routeId, cancellationToken);
        return route is null ? TripErrors.RouteNotFound : await catalog.ToDetailAsync(route, "en", cancellationToken);
    }

    public async Task<Result<RouteDetail>> CreateRouteAsync(CreateRouteRequest request, CancellationToken cancellationToken)
    {
        if (await createRouteValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var code = request.Code.Trim().ToUpperInvariant();
        var slug = string.IsNullOrWhiteSpace(request.Slug) ? Slugify(request.Name) : request.Slug.Trim().ToLowerInvariant();
        if (await db.Routes.IgnoreQueryFilters().AnyAsync(route => route.Code == code || route.Slug == slug, cancellationToken))
        {
            return TripErrors.RouteCodeTaken;
        }

        if (await CheckStopsExistAsync(request.Stops, cancellationToken) is { } missing)
        {
            return missing;
        }

        var route = new Route(Guid.NewGuid(), code, slug, request.Name, request.FromStopId, request.ToStopId, request.DistanceKm, request.EstimatedDurationMinutes);
        route.SetStops(ToStopTuples(request.Stops));
        db.Routes.Add(route);
        await db.SaveChangesAsync(cancellationToken);
        return await catalog.ToDetailAsync(route, "en", cancellationToken);
    }

    public async Task<Result<RouteDetail>> UpdateRouteAsync(Guid routeId, UpdateRouteRequest request, CancellationToken cancellationToken)
    {
        if (await updateRouteValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var route = await db.Routes.Include(item => item.Stops).FirstOrDefaultAsync(item => item.Id == routeId, cancellationToken);
        if (route is null)
        {
            return TripErrors.RouteNotFound;
        }

        route.Update(request.Name, request.DistanceKm, request.EstimatedDurationMinutes);
        await db.SaveChangesAsync(cancellationToken);
        return await catalog.ToDetailAsync(route, "en", cancellationToken);
    }

    /// <summary>
    /// Replaces the route's stops in one transaction. The old rows are deleted first because the new ones reuse
    /// their keys (route, sequence). Trips keep their times; the new offsets are used for search from now on.
    /// </summary>
    public async Task<Result<RouteDetail>> ReplaceStopsAsync(Guid routeId, ReplaceRouteStopsRequest request, CancellationToken cancellationToken)
    {
        if (await replaceStopsValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (!await db.Routes.AnyAsync(item => item.Id == routeId, cancellationToken))
        {
            return TripErrors.RouteNotFound;
        }

        if (await CheckStopsExistAsync(request.Stops, cancellationToken) is { } missing)
        {
            return missing;
        }

        var strategy = db.Database.CreateExecutionStrategy();
        var route = await strategy.ExecuteAsync(async token =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            await db.RouteStops.Where(stop => stop.RouteId == routeId).ExecuteDeleteAsync(token);

            // Loaded without its stops: they were just deleted, and the new ones are inserted.
            var tracked = await db.Routes.FirstAsync(item => item.Id == routeId, token);
            tracked.SetStops(ToStopTuples(request.Stops));
            await db.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
            return tracked;
        }, cancellationToken);

        return await catalog.ToDetailAsync(route, "en", cancellationToken);
    }

    public async Task<Result<RouteDetail>> SetRouteActiveAsync(Guid routeId, bool isActive, CancellationToken cancellationToken)
    {
        var route = await db.Routes.Include(item => item.Stops).FirstOrDefaultAsync(item => item.Id == routeId, cancellationToken);
        if (route is null)
        {
            return TripErrors.RouteNotFound;
        }

        if (!isActive && await db.Schedules.AnyAsync(schedule => schedule.RouteId == routeId && schedule.IsActive, cancellationToken))
        {
            return Error.BusinessRule("route.has_schedules", "Active schedules run on this route. Deactivate them first.");
        }

        if (isActive)
        {
            route.Activate();
        }
        else
        {
            route.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);
        return await catalog.ToDetailAsync(route, "en", cancellationToken);
    }

    // ---------------- Seat layouts ----------------

    public async Task<IReadOnlyList<SeatLayoutResponse>> ListLayoutsAsync(CancellationToken cancellationToken)
    {
        var layouts = await db.SeatLayouts.AsNoTracking().Include(layout => layout.Seats).OrderBy(layout => layout.VehicleType).ThenBy(layout => layout.Name).ToListAsync(cancellationToken);
        return layouts.Select(CatalogService.ToResponse).ToList();
    }

    public async Task<Result<SeatLayoutResponse>> GetLayoutAsync(Guid layoutId, CancellationToken cancellationToken)
    {
        var layout = await db.SeatLayouts.AsNoTracking().Include(item => item.Seats).FirstOrDefaultAsync(item => item.Id == layoutId, cancellationToken);
        return layout is null ? TripErrors.LayoutNotFound : CatalogService.ToResponse(layout);
    }

    /// <summary>Layouts cannot be edited once used by schedules (seat numbers are booked); create a new one instead.</summary>
    public async Task<Result<SeatLayoutResponse>> CreateLayoutAsync(CreateSeatLayoutRequest request, CancellationToken cancellationToken)
    {
        if (await layoutValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var name = request.Name.Trim();
        if (await db.SeatLayouts.AnyAsync(layout => layout.Name == name && layout.OwnerId == request.OwnerId, cancellationToken))
        {
            return TripErrors.LayoutNameTaken;
        }

        if (request.OwnerId is { } ownerId && !await db.Operators.AnyAsync(item => item.OwnerId == ownerId, cancellationToken))
        {
            return TripErrors.NotAnOperator;
        }

        var layout = new SeatLayout(Guid.NewGuid(), name, request.VehicleType, request.Rows, request.Columns, request.Decks, request.OwnerId);
        foreach (var cell in request.Cells)
        {
            layout.AddCell(cell.Label, cell.Row, cell.Column, cell.SeatType, cell.Deck, cell.IsWindow, cell.LadiesOnly);
        }

        db.SeatLayouts.Add(layout);
        await db.SaveChangesAsync(cancellationToken);
        return CatalogService.ToResponse(layout);
    }

    // ---------------- helpers ----------------

    internal static string Slugify(string name)
    {
        var slug = NonSlugCharacters().Replace(name.Trim().ToLowerInvariant().Replace("⇄", "-", StringComparison.Ordinal), "-").Trim('-');
        return slug.Length > 80 ? slug[..80].TrimEnd('-') : slug;
    }

    private async Task<Error?> CheckStopsExistAsync(IReadOnlyList<RouteStopRequest> stops, CancellationToken cancellationToken)
    {
        var ids = stops.Select(stop => stop.StopId).Distinct().ToList();
        var found = await db.Stops.CountAsync(stop => ids.Contains(stop.Id) && stop.IsActive, cancellationToken);
        return found == ids.Count ? null : Error.BusinessRule("route.unknown_stop", "Every stop must exist and be active.");
    }

    private static List<(Guid StopId, int MinutesFromStart, decimal DistanceFromStartKm, bool AllowsPickup, bool AllowsDrop)> ToStopTuples(IReadOnlyList<RouteStopRequest> stops) =>
        stops.Select(stop => (stop.StopId, stop.MinutesFromStart, stop.DistanceFromStartKm, stop.AllowsPickup, stop.AllowsDrop)).ToList();

    private static AdminStopResponse ToResponse(Stop stop) =>
        new(
            stop.Id,
            stop.Code,
            stop.NameEn,
            stop.NameTa,
            stop.NameSi,
            stop.District,
            stop.StopType,
            stop.Latitude,
            stop.Longitude,
            stop.AirportCode,
            stop.IsActive,
            stop.PickupPoints
                .Where(point => !point.IsDeleted)
                .OrderBy(point => point.SortOrder)
                .Select(point => new AdminPickupPointResponse(point.Id, point.NameEn, point.NameTa, point.NameSi, point.Landmark, point.Latitude, point.Longitude, point.SortOrder, point.IsActive))
                .ToList());

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugCharacters();
}
