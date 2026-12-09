using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.Application.Abstractions;

/// <summary>Trip Service's price quote for part of a trip (HTTP, through service discovery).</summary>
public interface ITripCatalog
{
    Task<Result<TripSegmentQuote>> QuoteAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string languageCode, CancellationToken cancellationToken);
}
