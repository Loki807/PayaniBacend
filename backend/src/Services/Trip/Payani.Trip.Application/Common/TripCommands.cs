using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Trip.Application.Abstractions;
using Payani.Trip.Application.Owners;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Common;

/// <summary>Actions that both owners and admins take on trips and transfer rates.</summary>
public sealed class TripCommands(ITripDbContext db, ICurrentUser currentUser, IIntegrationEventPublisher events)
{
    /// <summary>Cancels the trip and publishes TripCancelled (Booking Service cancels and refunds its bookings).</summary>
    public async Task CancelAsync(TripEntity trip, string reason, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trip);
        trip.Cancel(reason);
        await events.PublishAsync(new TripCancelled(trip.Id, trip.OwnerId, trip.CancellationReason!, currentUser.RequireUserId()), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TransferRateResponse>> ToResponsesAsync(IReadOnlyList<TransferRate> rates, CancellationToken cancellationToken)
    {
        var ownerIds = rates.Select(rate => rate.OwnerId).Distinct().ToList();
        var airportIds = rates.Select(rate => rate.AirportStopId).Distinct().ToList();
        var operators = await db.Operators.AsNoTracking().Where(item => ownerIds.Contains(item.OwnerId)).ToDictionaryAsync(item => item.OwnerId, item => item.BusinessName, cancellationToken);
        var airports = await db.Stops.AsNoTracking().IgnoreQueryFilters().Where(stop => airportIds.Contains(stop.Id)).ToDictionaryAsync(stop => stop.Id, stop => stop.NameEn, cancellationToken);
        return rates.Select(rate => new TransferRateResponse(
                rate.Id,
                rate.OwnerId,
                operators.GetValueOrDefault(rate.OwnerId, string.Empty),
                rate.AirportStopId,
                airports.GetValueOrDefault(rate.AirportStopId, string.Empty),
                rate.DestinationStopId,
                rate.Destination,
                rate.VehicleType,
                rate.MaxPassengers,
                rate.Price,
                rate.HasAirConditioning,
                rate.IsActive))
            .ToList();
    }
}
