using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>
/// A repeating service, for example "Yarl Express night bus, Jaffna to Colombo, 21:30 daily". Trips are generated
/// from schedules for each service date.
/// </summary>
public sealed class Schedule : AggregateRoot
{
    private Schedule()
    {
    }

    public Schedule(Guid id, Guid ownerId, Guid routeId, Guid vehicleId, Guid seatLayoutId, TripType tripType, TimeOnly departureTimeLocal, int durationMinutes, DaysOfWeek days, DateOnly validFrom, decimal seatPrice, bool hasAirConditioning)
        : base(id)
    {
        if (tripType is not (TripType.Bus or TripType.SharedVan))
        {
            throw new DomainException("schedule.trip_type", "Schedules are for buses and shared vans; private and airport hires are booked on request.");
        }

        if (days == DaysOfWeek.None)
        {
            throw new DomainException("schedule.days", "Pick at least one day.");
        }

        if (seatPrice <= 0 || durationMinutes <= 0)
        {
            throw new DomainException("schedule.values", "Price and duration must be positive.");
        }

        OwnerId = ownerId;
        RouteId = routeId;
        VehicleId = vehicleId;
        SeatLayoutId = seatLayoutId;
        TripType = tripType;
        DepartureTimeLocal = departureTimeLocal;
        DurationMinutes = durationMinutes;
        Days = days;
        ValidFrom = validFrom;
        SeatPrice = seatPrice;
        HasAirConditioning = hasAirConditioning;
        IsActive = true;
    }

    public Guid OwnerId { get; private set; }

    public Guid RouteId { get; private set; }

    public Guid VehicleId { get; private set; }

    public Guid? DefaultDriverId { get; private set; }

    public Guid SeatLayoutId { get; private set; }

    public TripType TripType { get; private set; }

    /// <summary>Departure time in Asia/Colombo.</summary>
    public TimeOnly DepartureTimeLocal { get; private set; }

    public int DurationMinutes { get; private set; }

    public DaysOfWeek Days { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    public DateOnly? ValidTo { get; private set; }

    /// <summary>LKR per seat.</summary>
    public decimal SeatPrice { get; private set; }

    public bool HasAirConditioning { get; private set; }

    public bool IsActive { get; private set; }

    public bool RunsOn(DateOnly serviceDate) =>
        IsActive && serviceDate >= ValidFrom && (ValidTo is null || serviceDate <= ValidTo) && Days.Includes(serviceDate.DayOfWeek);

    public void AssignDefaultDriver(Guid? driverId) => DefaultDriverId = driverId;

    /// <summary>Changes apply to trips generated from now on; trips that already exist keep their time and price.</summary>
    public void Update(TimeOnly departureTimeLocal, int durationMinutes, DaysOfWeek days, decimal seatPrice, bool hasAirConditioning, DateOnly? validTo)
    {
        if (days == DaysOfWeek.None)
        {
            throw new DomainException("schedule.days", "Pick at least one day.");
        }

        if (seatPrice <= 0 || durationMinutes <= 0)
        {
            throw new DomainException("schedule.values", "Price and duration must be positive.");
        }

        if (validTo is { } end && end < ValidFrom)
        {
            throw new DomainException("schedule.valid_to", "The end date must be after the start date.");
        }

        DepartureTimeLocal = departureTimeLocal;
        DurationMinutes = durationMinutes;
        Days = days;
        SeatPrice = seatPrice;
        HasAirConditioning = hasAirConditioning;
        ValidTo = validTo;
    }

    public void End(DateOnly lastServiceDate) => ValidTo = lastServiceDate;

    public void Deactivate() => IsActive = false;

    /// <summary>Builds the trip for one service date (the caller checks it does not exist yet).</summary>
    public Trip CreateTrip(DateOnly serviceDate, int totalSeats, VehicleType vehicleType)
    {
        if (!RunsOn(serviceDate))
        {
            throw new DomainException("schedule.not_running", $"This schedule does not run on {serviceDate:yyyy-MM-dd}.");
        }

        var departureUtc = SriLankaTime.ToUtc(serviceDate.ToDateTime(DepartureTimeLocal));
        return Trip.Create(Guid.NewGuid(), OwnerId, RouteId, VehicleId, SeatLayoutId, TripType, serviceDate, departureUtc, departureUtc.AddMinutes(DurationMinutes), SeatPrice, totalSeats, HasAirConditioning, vehicleType, Id, DefaultDriverId);
    }
}
