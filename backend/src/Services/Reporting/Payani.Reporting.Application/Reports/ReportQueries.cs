using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Reporting.Application.Reports;

/// <summary>The admin dashboard and exports. Dates are Sri Lanka booking dates, both ends included.</summary>
public sealed class ReportQueries(IReportingDbContext db, TimeProvider time)
{
    public const int MaxDays = 366;
    private const int TopCount = 10;

    public static readonly Error RangeError = Error.BusinessRule("report.range", $"Choose a period of 1 to {MaxDays} days.");

    public async Task<Result<DashboardResponse>> DashboardAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var range = Range(from, to);
        if (range is null)
        {
            return RangeError;
        }

        var (start, end) = range.Value;
        var days = end.DayNumber - start.DayNumber + 1;
        var previousEnd = start.AddDays(-1);
        var previousStart = previousEnd.AddDays(-(days - 1));

        var rows = await db.DailySales.AsNoTracking()
            .Where(summary => summary.Date >= previousStart && summary.Date <= end)
            .ToListAsync(cancellationToken);
        var current = rows.Where(row => row.Date >= start).ToList();
        var previous = rows.Where(row => row.Date < start).ToList();

        var daily = Enumerable.Range(0, days)
            .Select(offset => start.AddDays(offset))
            .Select(day =>
            {
                var ofDay = current.Where(row => row.Date == day).ToList();
                return new DailyPoint(day, ofDay.Sum(row => row.Bookings), ofDay.Sum(row => row.Seats), ofDay.Sum(row => row.GrossFare + row.BookingFees - row.Discounts), ofDay.Sum(row => row.PlatformRevenue), ofDay.Sum(row => row.Cancellations));
            })
            .ToList();

        var byTripType = current.GroupBy(row => row.TripType)
            .Select(group => new TripTypeTotals(group.Key, group.Sum(row => row.Bookings), group.Sum(row => row.Seats), group.Sum(row => row.GrossFare + row.BookingFees - row.Discounts), group.Sum(row => row.PlatformRevenue)))
            .OrderByDescending(item => item.Sales)
            .ToList();

        var facts = db.BookingFacts.AsNoTracking().Where(fact => fact.BookedDate >= start && fact.BookedDate <= end);
        var routeRows = await facts
            .Where(fact => fact.RouteId != null && !fact.IsCancelled)
            .GroupBy(fact => fact.RouteId!.Value)
            .Select(group => new
            {
                RouteId = group.Key,
                Bookings = group.Count(),
                Seats = group.Sum(fact => fact.SeatCount),
                Sales = group.Sum(fact => fact.FareAmount + fact.BookingFee - fact.Discount),
                Name = group.Max(fact => fact.RouteName),
            })
            .OrderByDescending(row => row.Seats).ThenByDescending(row => row.Sales)
            .Take(TopCount)
            .ToListAsync(cancellationToken);
        var routeIds = routeRows.Select(row => row.RouteId).ToList();
        var routeNames = await db.Routes.AsNoTracking()
            .Where(route => routeIds.Contains(route.RouteId))
            .ToDictionaryAsync(route => route.RouteId, route => route.FromCity + " → " + route.ToCity, cancellationToken);
        var topRoutes = routeRows
            .Select(row => new RouteTotals(row.RouteId, routeNames.GetValueOrDefault(row.RouteId) ?? row.Name ?? string.Empty, row.Bookings, row.Seats, row.Sales))
            .ToList();

        var operatorRows = await facts
            .GroupBy(fact => fact.OwnerId)
            .Select(group => new
            {
                OwnerId = group.Key,
                Name = group.Max(fact => fact.OperatorName),
                Bookings = group.Count(fact => !fact.IsCancelled),
                Cancellations = group.Count(fact => fact.IsCancelled),
                Fares = group.Sum(fact => fact.FareAmount),
                Commission = group.Sum(fact => fact.Commission),
            })
            .OrderByDescending(row => row.Fares)
            .Take(TopCount)
            .ToListAsync(cancellationToken);
        var topOperators = operatorRows
            .Select(row => new OperatorTotals(row.OwnerId, row.Name, row.Bookings, row.Cancellations, row.Fares, row.Commission))
            .ToList();

        return new DashboardResponse(start, end, Totals(current), Totals(previous), daily, byTripType, topRoutes, topOperators, Money.Lkr);
    }

    /// <summary>Every booking of the period as CSV (UTF-8 with BOM so Excel shows Tamil and Sinhala route names).</summary>
    public async Task<Result<CsvFile>> BookingsCsvAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var range = Range(from, to);
        if (range is null)
        {
            return RangeError;
        }

        var (start, end) = range.Value;
        var facts = await db.BookingFacts.AsNoTracking()
            .Where(fact => fact.BookedDate >= start && fact.BookedDate <= end)
            .OrderBy(fact => fact.BookedAt)
            .ToListAsync(cancellationToken);

        var csv = new StringBuilder();
        csv.AppendLine("Reference,Booked (Sri Lanka),Travel date,Trip type,Route,Operator,Payment,Seats,Fare,Booking fee,Discount,Total paid,Commission,Payani revenue,Cancelled,Refunded");
        foreach (var fact in facts)
        {
            csv.AppendJoin(',', new[]
            {
                fact.Reference,
                SriLankaTime.ToLocal(fact.BookedAt).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                fact.TravelDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                fact.TripType.ToString(),
                Csv(fact.RouteName),
                Csv(fact.OperatorName),
                fact.PaymentMethod.ToString(),
                fact.SeatCount.ToString(CultureInfo.InvariantCulture),
                Amount(fact.FareAmount),
                Amount(fact.BookingFee),
                Amount(fact.Discount),
                Amount(fact.TotalPaid),
                Amount(fact.Commission),
                Amount(fact.PlatformRevenue),
                fact.IsCancelled ? "yes" : "no",
                Amount(fact.RefundAmount),
            });
            csv.AppendLine();
        }

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
        return new CsvFile($"payani-bookings-{start:yyyy-MM-dd}-to-{end:yyyy-MM-dd}.csv", bytes);
    }

    /// <summary>The period asked for, or the last 30 days; null when it is not 1 to <see cref="MaxDays"/> days.</summary>
    private (DateOnly Start, DateOnly End)? Range(DateOnly? from, DateOnly? to)
    {
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        var end = to ?? today;
        var start = from ?? end.AddDays(-29);
        var days = end.DayNumber - start.DayNumber + 1;
        return days is < 1 or > MaxDays ? null : (start, end);
    }

    private static SalesTotals Totals(IReadOnlyCollection<Domain.DailySalesSummary> rows) => new(
        rows.Sum(row => row.Bookings),
        rows.Sum(row => row.Seats),
        rows.Sum(row => row.Cancellations),
        rows.Sum(row => row.GrossFare),
        rows.Sum(row => row.BookingFees),
        rows.Sum(row => row.Discounts),
        rows.Sum(row => row.GrossFare + row.BookingFees - row.Discounts),
        rows.Sum(row => row.Commission),
        rows.Sum(row => row.Refunds),
        rows.Sum(row => row.PlatformRevenue),
        rows.Sum(row => row.OnlineAmount),
        rows.Sum(row => row.CashAmount));

    private static string Amount(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Csv(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        if (value[0] is '=' or '+' or '-' or '@')
        {
            value = "'" + value;
        }

        return value.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : value;
    }
}

/// <summary>
/// Money totals of a period. Sales is what customers paid (fare + booking fee - discount, cancelled bookings
/// included); Refunds is what was paid back; PlatformRevenue is commission plus booking fees kept, less discounts.
/// </summary>
public sealed record SalesTotals(
    int Bookings,
    int Seats,
    int Cancellations,
    decimal Fares,
    decimal BookingFees,
    decimal Discounts,
    decimal Sales,
    decimal Commission,
    decimal Refunds,
    decimal PlatformRevenue,
    decimal Online,
    decimal Cash);

public sealed record DailyPoint(DateOnly Date, int Bookings, int Seats, decimal Sales, decimal PlatformRevenue, int Cancellations);

public sealed record TripTypeTotals(TripType TripType, int Bookings, int Seats, decimal Sales, decimal PlatformRevenue);

public sealed record RouteTotals(Guid RouteId, string Name, int Bookings, int Seats, decimal Sales);

public sealed record OperatorTotals(Guid OwnerId, string? Name, int Bookings, int Cancellations, decimal Fares, decimal Commission);

public sealed record DashboardResponse(
    DateOnly From,
    DateOnly To,
    SalesTotals Totals,
    SalesTotals PreviousPeriod,
    IReadOnlyList<DailyPoint> Daily,
    IReadOnlyList<TripTypeTotals> ByTripType,
    IReadOnlyList<RouteTotals> TopRoutes,
    IReadOnlyList<OperatorTotals> TopOperators,
    string Currency);

public sealed record CsvFile(string FileName, byte[] Content);

public sealed record RebuildRequest(DateOnly From, DateOnly To);

public sealed record RebuildResponse(int Rows);
