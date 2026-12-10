using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Tracking.Domain;

namespace Payani.Tracking.Application;

/// <summary>
/// Live tracking: the trip's state follows TripStarted / TripCompleted / TripCancelled, the driver app uploads GPS
/// fixes, every fix is kept 30 days, and the newest one is pushed to the people watching the trip.
/// </summary>
public sealed partial class TrackingService(
    ITrackingDbContext db,
    ICurrentUser currentUser,
    ILiveTripNotifier notifier,
    IValidator<PositionBatch> batchValidator,
    TimeProvider time,
    ILogger<TrackingService> logger)
{
    /// <summary>GPS history older than this is deleted.</summary>
    public static readonly TimeSpan KeepHistory = TimeSpan.FromDays(30);

    public async Task OnTripStartedAsync(TripStarted message, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.FirstOrDefaultAsync(item => item.TripId == message.TripId, cancellationToken);
        if (trip is null)
        {
            trip = new TripTracking(message.TripId, message.OwnerId, message.VehicleId, message.DriverId, message.StartedAtUtc);
            db.Trips.Add(trip);
        }

        if (trip.Status != TrackingStatus.NotStarted)
        {
            return;
        }

        trip.Start(message.DriverId, message.StartedAtUtc);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.StatusAsync(ToState(trip), cancellationToken);
        LogStarted(message.TripId);
    }

    public async Task OnTripCompletedAsync(TripCompleted message, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.FirstOrDefaultAsync(item => item.TripId == message.TripId, cancellationToken);
        if (trip is not { Status: TrackingStatus.InProgress })
        {
            return;
        }

        trip.Complete(message.CompletedAtUtc);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.StatusAsync(ToState(trip), cancellationToken);
    }

    public async Task OnTripCancelledAsync(TripCancelled message, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.FirstOrDefaultAsync(item => item.TripId == message.TripId, cancellationToken);
        if (trip is null || trip.Status is TrackingStatus.Completed or TrackingStatus.Cancelled)
        {
            return;
        }

        trip.Cancel();
        await db.SaveChangesAsync(cancellationToken);
        await notifier.StatusAsync(ToState(trip), cancellationToken);
    }

    /// <summary>Stores GPS fixes from the driver app of the trip's owner and pushes the newest one.</summary>
    public async Task<Result<PositionBatchResult>> RecordAsync(Guid tripId, PositionBatch batch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (await batchValidator.ValidateToErrorAsync(batch, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var trip = await db.Trips.FirstOrDefaultAsync(item => item.TripId == tripId, cancellationToken);
        if (trip is null)
        {
            // TripStarted may still be on its way from Trip or Booking Service; the app sends again shortly.
            return TrackingErrors.NotStarted;
        }

        if (trip.OwnerId != currentUser.OwnerId)
        {
            return TrackingErrors.TripNotFound;
        }

        if (trip.Status == TrackingStatus.NotStarted)
        {
            return TrackingErrors.NotStarted;
        }

        if (trip.Status != TrackingStatus.InProgress)
        {
            return TrackingErrors.NotRunning;
        }

        var now = time.GetUtcNow().UtcDateTime;
        var sender = currentUser.DriverId ?? currentUser.RequireUserId();
        var previous = trip.LastPositionAt;

        // Fixes from the phone's future (a wrong clock) are taken as received now.
        var fixes = batch.Positions
            .Select(fix => fix with { RecordedAtUtc = Min(DateTime.SpecifyKind(fix.RecordedAtUtc, DateTimeKind.Utc), now) })
            .Where(fix => trip.StartedAt is not { } started || fix.RecordedAtUtc >= started.AddMinutes(-5))
            .OrderBy(fix => fix.RecordedAtUtc)
            .ToList();
        foreach (var fix in fixes)
        {
            db.LocationPoints.Add(new LocationPoint(trip.TripId, sender, Round(fix.Latitude, 6), Round(fix.Longitude, 6), Round(fix.SpeedKmh, 1), Round(fix.Heading, 1), Round(fix.AccuracyMeters, 1), fix.RecordedAtUtc, now));
            trip.RecordPosition(Round(fix.Latitude, 6), Round(fix.Longitude, 6), Round(fix.SpeedKmh, 1), Round(fix.Heading, 1), fix.RecordedAtUtc);
        }

        await db.SaveChangesAsync(cancellationToken);
        if (trip.LastPositionAt != previous && trip.LastLatitude is { } latitude && trip.LastLongitude is { } longitude)
        {
            await notifier.PositionAsync(new TripPositionMessage(trip.TripId, latitude, longitude, trip.LastSpeedKmh, trip.LastHeading, trip.LastPositionAt!.Value), cancellationToken);
        }

        return new PositionBatchResult(fixes.Count, ToState(trip));
    }

    /// <summary>The trip's live state; a trip that has not started yet reads as NotStarted.</summary>
    public async Task<TripLiveState> StateAsync(Guid tripId, CancellationToken cancellationToken)
    {
        var trip = await db.Trips.AsNoTracking().FirstOrDefaultAsync(item => item.TripId == tripId, cancellationToken);
        return trip is null ? new TripLiveState(tripId, TrackingStatus.NotStarted, null, null, null, null, null, null, null) : ToState(trip);
    }

    /// <summary>The owner of the trip, when it is tracked (used to let the owner's drivers watch).</summary>
    public Task<Guid?> OwnerOfAsync(Guid tripId, CancellationToken cancellationToken) =>
        db.Trips.AsNoTracking().Where(item => item.TripId == tripId).Select(item => (Guid?)item.OwnerId).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Trips running now, for the admin panel.</summary>
    public async Task<IReadOnlyList<TripLiveState>> RunningAsync(CancellationToken cancellationToken)
    {
        var trips = await db.Trips.AsNoTracking()
            .Where(item => item.Status == TrackingStatus.InProgress)
            .OrderBy(item => item.StartedAt)
            .Take(500)
            .ToListAsync(cancellationToken);
        return trips.Select(ToState).ToList();
    }

    /// <summary>Hangfire: deletes GPS history older than 30 days.</summary>
    public async Task<int> PurgeHistoryAsync(CancellationToken cancellationToken)
    {
        var cutoff = time.GetUtcNow().UtcDateTime - KeepHistory;
        var deleted = await db.LocationPoints.Where(point => point.ReceivedAt < cutoff).ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            LogPurged(deleted);
        }

        return deleted;
    }

    public static TripLiveState ToState(TripTracking trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return new TripLiveState(trip.TripId, trip.Status, trip.StartedAt, trip.CompletedAt, trip.LastLatitude, trip.LastLongitude, trip.LastSpeedKmh, trip.LastHeading, trip.LastPositionAt);
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;

    private static decimal Round(decimal value, int decimals) => decimal.Round(value, decimals);

    private static decimal? Round(decimal? value, int decimals) => value is { } number ? decimal.Round(number, decimals) : null;

    [LoggerMessage(Level = LogLevel.Information, Message = "Tracking trip {TripId}")]
    private partial void LogStarted(Guid tripId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} GPS points older than 30 days")]
    private partial void LogPurged(int count);
}
