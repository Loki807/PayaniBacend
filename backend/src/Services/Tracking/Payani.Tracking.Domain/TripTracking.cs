using Payani.BuildingBlocks.Domain;

namespace Payani.Tracking.Domain;

public enum TrackingStatus
{
    NotStarted = 1,
    InProgress = 2,
    Completed = 3,
    Cancelled = 4,
}

/// <summary>
/// Live state of one trip on its travel day: who drives it, whether it has started, and its last known position.
/// The live position goes to customers over SignalR; this row keeps the latest one for late joiners.
/// </summary>
public sealed class TripTracking : AggregateRoot
{
    private TripTracking()
    {
    }

    public TripTracking(Guid tripId, Guid ownerId, Guid? vehicleId, Guid? driverId, DateTime scheduledDepartureUtc)
        : base(Guid.NewGuid())
    {
        TripId = tripId;
        OwnerId = ownerId;
        VehicleId = vehicleId;
        DriverId = driverId;
        ScheduledDepartureUtc = scheduledDepartureUtc;
        Status = TrackingStatus.NotStarted;
    }

    public Guid TripId { get; private set; }

    public Guid OwnerId { get; private set; }

    /// <summary>Null for a fixed-price airport transfer, where the owner sends any suitable vehicle.</summary>
    public Guid? VehicleId { get; private set; }

    public Guid? DriverId { get; private set; }

    public DateTime ScheduledDepartureUtc { get; private set; }

    public TrackingStatus Status { get; private set; }

    public DateTime? StartedAt { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public decimal? LastLatitude { get; private set; }

    public decimal? LastLongitude { get; private set; }

    public decimal? LastSpeedKmh { get; private set; }

    public decimal? LastHeading { get; private set; }

    public DateTime? LastPositionAt { get; private set; }

    public void Start(Guid? driverId, DateTime utcNow)
    {
        if (Status != TrackingStatus.NotStarted)
        {
            throw new DomainException("tracking.already_started", "This trip has already started.");
        }

        DriverId = driverId ?? DriverId;
        Status = TrackingStatus.InProgress;
        StartedAt = utcNow;
    }

    public void RecordPosition(decimal latitude, decimal longitude, decimal? speedKmh, decimal? heading, DateTime recordedAtUtc)
    {
        if (Status != TrackingStatus.InProgress)
        {
            throw new DomainException("tracking.not_running", "Start the trip before sharing its location.");
        }

        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            throw new DomainException("tracking.position", "The position is not valid.");
        }

        if (LastPositionAt is { } last && recordedAtUtc <= last)
        {
            return;
        }

        LastLatitude = latitude;
        LastLongitude = longitude;
        LastSpeedKmh = speedKmh;
        LastHeading = heading;
        LastPositionAt = recordedAtUtc;
    }

    public void Complete(DateTime utcNow)
    {
        if (Status != TrackingStatus.InProgress)
        {
            throw new DomainException("tracking.not_running", "Only a running trip can be ended.");
        }

        Status = TrackingStatus.Completed;
        CompletedAt = utcNow;
    }

    public void Cancel() => Status = TrackingStatus.Cancelled;
}

/// <summary>
/// One GPS fix sent by the driver app (about every 10 seconds while a trip runs). Kept 30 days for complaints and
/// disputes; high volume, so it has a bigint key and no audit columns.
/// </summary>
public sealed class LocationPoint
{
    private LocationPoint()
    {
    }

    public LocationPoint(Guid tripId, Guid driverId, decimal latitude, decimal longitude, decimal? speedKmh, decimal? heading, decimal? accuracyMeters, DateTime recordedAtUtc, DateTime receivedAtUtc)
    {
        TripId = tripId;
        DriverId = driverId;
        Latitude = latitude;
        Longitude = longitude;
        SpeedKmh = speedKmh;
        Heading = heading;
        AccuracyMeters = accuracyMeters;
        RecordedAt = recordedAtUtc;
        ReceivedAt = receivedAtUtc;
    }

    public long Id { get; private set; }

    public Guid TripId { get; private set; }

    public Guid DriverId { get; private set; }

    public decimal Latitude { get; private set; }

    public decimal Longitude { get; private set; }

    public decimal? SpeedKmh { get; private set; }

    public decimal? Heading { get; private set; }

    public decimal? AccuracyMeters { get; private set; }

    /// <summary>Time on the phone when the fix was taken.</summary>
    public DateTime RecordedAt { get; private set; }

    public DateTime ReceivedAt { get; private set; }
}
