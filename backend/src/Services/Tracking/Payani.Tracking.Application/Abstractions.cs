using Microsoft.EntityFrameworkCore;
using Payani.Tracking.Domain;

namespace Payani.Tracking.Application;

/// <summary>TrackingDb as the application layer sees it.</summary>
public interface ITrackingDbContext
{
    DbSet<TripTracking> Trips { get; }

    DbSet<LocationPoint> LocationPoints { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Pushes live updates to everyone watching a trip (SignalR in the API).</summary>
public interface ILiveTripNotifier
{
    Task PositionAsync(TripPositionMessage position, CancellationToken cancellationToken);

    Task StatusAsync(TripLiveState state, CancellationToken cancellationToken);
}

/// <summary>Asks Booking Service whether the caller travels on a trip, with the caller's own access token.</summary>
public interface IBookingAccess
{
    /// <summary>True when the caller has a confirmed or completed booking on the trip.</summary>
    Task<bool> IsTravellingAsync(Guid tripId, string accessToken, CancellationToken cancellationToken);
}
