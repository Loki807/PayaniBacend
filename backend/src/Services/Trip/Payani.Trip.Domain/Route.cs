using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>An ordered list of stops from one town to another, for example Jaffna to Colombo via the A9.</summary>
public sealed class Route : AggregateRoot
{
    private readonly List<RouteStop> _stops = [];

    private Route()
    {
        Code = string.Empty;
        Slug = string.Empty;
        Name = string.Empty;
    }

    public Route(Guid id, string code, string slug, string name, Guid fromStopId, Guid toStopId, decimal distanceKm, int durationMinutes)
        : base(id)
    {
        if (fromStopId == toStopId)
        {
            throw new DomainException("route.same_stops", "A route must go between two different stops.");
        }

        Code = code.Trim().ToUpperInvariant();
        Slug = slug.Trim().ToLowerInvariant();
        Name = name.Trim();
        FromStopId = fromStopId;
        ToStopId = toStopId;
        DistanceKm = distanceKm;
        EstimatedDurationMinutes = durationMinutes;
        IsActive = true;
    }

    /// <summary>Unique code, for example JAF-CMB.</summary>
    public string Code { get; private set; }

    /// <summary>For SEO pages: /bus/jaffna-to-colombo.</summary>
    public string Slug { get; private set; }

    public string Name { get; private set; }

    public Guid FromStopId { get; private set; }

    public Guid ToStopId { get; private set; }

    public decimal DistanceKm { get; private set; }

    public int EstimatedDurationMinutes { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<RouteStop> Stops => _stops.OrderBy(stop => stop.Sequence).ToList().AsReadOnly();

    /// <summary>Adds the next stop. The first stop must be the origin and offsets must increase.</summary>
    public RouteStop AddStop(Guid stopId, int minutesFromStart, decimal distanceFromStartKm, bool allowsPickup, bool allowsDrop)
    {
        var last = _stops.MaxBy(stop => stop.Sequence);
        if (last is null && stopId != FromStopId)
        {
            throw new DomainException("route.first_stop", "The first stop must be the route's origin.");
        }

        if (last is not null && (minutesFromStart <= last.MinutesFromStart || distanceFromStartKm < last.DistanceFromStartKm))
        {
            throw new DomainException("route.stop_order", "Each stop must come after the previous one.");
        }

        if (_stops.Any(stop => stop.StopId == stopId))
        {
            throw new DomainException("route.duplicate_stop", "This stop is already on the route.");
        }

        var routeStop = new RouteStop(Id, stopId, (last?.Sequence ?? 0) + 1, minutesFromStart, distanceFromStartKm, allowsPickup, allowsDrop);
        _stops.Add(routeStop);
        return routeStop;
    }

    public void Update(string name, decimal distanceKm, int durationMinutes)
    {
        if (string.IsNullOrWhiteSpace(name) || distanceKm <= 0 || durationMinutes <= 0)
        {
            throw new DomainException("route.values", "Name, distance and duration are required.");
        }

        Name = name.Trim();
        DistanceKm = distanceKm;
        EstimatedDurationMinutes = durationMinutes;
    }

    /// <summary>
    /// Sets the stops in travel order. The first must be the origin and the last the destination.
    /// The caller removes the old rows first (their keys are reused).
    /// </summary>
    public void SetStops(IReadOnlyList<(Guid StopId, int MinutesFromStart, decimal DistanceFromStartKm, bool AllowsPickup, bool AllowsDrop)> stops)
    {
        ArgumentNullException.ThrowIfNull(stops);
        if (stops.Count < 2 || stops[^1].StopId != ToStopId)
        {
            throw new DomainException("route.last_stop", "The last stop must be the route's destination.");
        }

        _stops.Clear();
        foreach (var stop in stops)
        {
            AddStop(stop.StopId, stop.MinutesFromStart, stop.DistanceFromStartKm, stop.AllowsPickup, stop.AllowsDrop);
        }
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>One stop on a route, with its time and distance from the start.</summary>
public sealed class RouteStop
{
    private RouteStop()
    {
    }

    internal RouteStop(Guid routeId, Guid stopId, int sequence, int minutesFromStart, decimal distanceFromStartKm, bool allowsPickup, bool allowsDrop)
    {
        RouteId = routeId;
        StopId = stopId;
        Sequence = sequence;
        MinutesFromStart = minutesFromStart;
        DistanceFromStartKm = distanceFromStartKm;
        AllowsPickup = allowsPickup;
        AllowsDrop = allowsDrop;
    }

    public Guid RouteId { get; private set; }

    public Guid StopId { get; private set; }

    public int Sequence { get; private set; }

    public int MinutesFromStart { get; private set; }

    public decimal DistanceFromStartKm { get; private set; }

    public bool AllowsPickup { get; private set; }

    public bool AllowsDrop { get; private set; }
}
