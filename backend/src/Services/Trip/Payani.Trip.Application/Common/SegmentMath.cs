namespace Payani.Trip.Application.Common;

/// <summary>Times and prices for travelling part of a route (for example Vavuniya to Colombo on a Jaffna bus).</summary>
public static class SegmentMath
{
    /// <summary>
    /// When the bus reaches a stop. Route offsets are scaled to the trip's own duration, so a schedule that is
    /// slower or faster than the route's estimate still arrives at the destination at its arrival time.
    /// </summary>
    public static DateTime TimeAtStop(DateTime departureUtc, DateTime arrivalUtc, int stopMinutesFromStart, int routeTotalMinutes)
    {
        if (routeTotalMinutes <= 0)
        {
            return departureUtc;
        }

        var tripMinutes = (arrivalUtc - departureUtc).TotalMinutes;
        var offset = stopMinutesFromStart * tripMinutes / routeTotalMinutes;
        return DateTime.SpecifyKind(departureUtc.AddMinutes(Math.Round(offset)), DateTimeKind.Utc);
    }

    /// <summary>
    /// Fare for a part of the route: the owner's fare for that pair when set, the full seat price for the whole
    /// route, otherwise the seat price shared by distance and rounded up to the next 10 rupees.
    /// </summary>
    public static decimal Fare(decimal seatPrice, decimal? explicitFare, decimal fromKm, decimal toKm, decimal routeKm)
    {
        if (explicitFare is { } fare)
        {
            return fare;
        }

        if (routeKm <= 0 || (fromKm <= 0 && toKm >= routeKm))
        {
            return seatPrice;
        }

        var share = Math.Clamp((toKm - fromKm) / routeKm, 0m, 1m);
        var price = Math.Ceiling(seatPrice * share / 10m) * 10m;
        return Math.Min(Math.Max(price, 10m), seatPrice);
    }
}
