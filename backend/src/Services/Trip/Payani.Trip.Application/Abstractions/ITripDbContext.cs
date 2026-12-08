using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Payani.Trip.Domain;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.Application.Abstractions;

public interface ITripDbContext
{
    DbSet<Stop> Stops { get; }

    DbSet<PickupPoint> PickupPoints { get; }

    DbSet<Route> Routes { get; }

    DbSet<RouteStop> RouteStops { get; }

    DbSet<SeatLayout> SeatLayouts { get; }

    DbSet<Schedule> Schedules { get; }

    DbSet<TripEntity> Trips { get; }

    DbSet<PricingRule> PricingRules { get; }

    DbSet<BookingFeeRule> BookingFeeRules { get; }

    DbSet<TransferRate> TransferRates { get; }

    DbSet<CancellationPolicy> CancellationPolicies { get; }

    /// <summary>Approved owners (copied from Fleet Service events).</summary>
    DbSet<Operator> Operators { get; }

    /// <summary>Approved vehicles (copied from Fleet Service events).</summary>
    DbSet<FleetVehicle> FleetVehicles { get; }

    /// <summary>Approved drivers (copied from Fleet Service events).</summary>
    DbSet<FleetDriver> FleetDrivers { get; }

    DatabaseFacade Database { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
