using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Abstractions;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Scheduling;

public sealed record GenerateTripsRequest(DateOnly? FromDate, int Days = TripGenerationService.DefaultDays, Guid? ScheduleId = null);

public sealed record GenerateTripsResult(DateOnly FromDate, DateOnly ToDate, int TripsCreated);

/// <summary>
/// Generates trips and publishes a TripCreated event for each one through the outbox, so Booking Service builds
/// its seat inventory. Used by the nightly Hangfire job and the admin "generate now" button.
/// </summary>
public sealed partial class TripGenerationService(
    ITripDbContext db,
    TripGenerator generator,
    IIntegrationEventPublisher events,
    TimeProvider time,
    ILogger<TripGenerationService> logger)
{
    /// <summary>How far ahead trips are opened for booking by default.</summary>
    public const int DefaultDays = 30;

    public async Task<GenerateTripsResult> GenerateAsync(GenerateTripsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var today = DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
        var fromDate = request.FromDate is { } requested && requested > today ? requested : today;
        var days = Math.Clamp(request.Days, 1, TripGenerator.MaxDays);

        var created = await generator.GenerateAsync(fromDate, days, request.ScheduleId, PublishCreatedAsync, cancellationToken);
        LogGenerated(logger, created.Count, fromDate, days);
        return new GenerateTripsResult(fromDate, fromDate.AddDays(days - 1), created.Count);
    }

    /// <summary>Entry point for the recurring job.</summary>
    public Task RunNightlyAsync(CancellationToken cancellationToken) =>
        GenerateAsync(new GenerateTripsRequest(null), cancellationToken);

    private async Task PublishCreatedAsync(IReadOnlyList<TripEntity> trips, CancellationToken cancellationToken)
    {
        var routeIds = trips.Select(trip => trip.RouteId).Distinct().ToList();
        var routes = await db.Routes.AsNoTracking()
            .Where(route => routeIds.Contains(route.Id))
            .Select(route => new { route.Id, route.FromStopId, route.ToStopId })
            .ToDictionaryAsync(route => route.Id, cancellationToken);
        var stopIds = routes.Values.SelectMany(route => new[] { route.FromStopId, route.ToStopId }).Distinct().ToList();
        var names = await db.Stops.AsNoTracking()
            .Where(stop => stopIds.Contains(stop.Id))
            .ToDictionaryAsync(stop => stop.Id, stop => stop.NameEn, cancellationToken);

        foreach (var trip in trips)
        {
            var route = routes[trip.RouteId];
            await events.PublishAsync(
                new TripCreated(
                    trip.Id,
                    trip.RouteId,
                    trip.OwnerId,
                    trip.VehicleId,
                    trip.TripType,
                    names[route.FromStopId],
                    names[route.ToStopId],
                    trip.DepartureUtc,
                    trip.TotalSeats,
                    trip.SeatPrice,
                    trip.Currency),
                cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Generated {Count} trips for {Days} days from {FromDate}")]
    private static partial void LogGenerated(ILogger logger, int count, DateOnly fromDate, int days);
}
