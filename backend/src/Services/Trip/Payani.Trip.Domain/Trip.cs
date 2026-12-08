using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>One departure customers can book, for example the 21:30 Jaffna to Colombo bus on 24 December.</summary>
public sealed class Trip : AggregateRoot
{
    private readonly List<TripFare> _fares = [];

    private Trip()
    {
        Currency = Money.Lkr;
    }

    private Trip(Guid id)
        : base(id)
    {
        Currency = Money.Lkr;
    }

    public Guid? ScheduleId { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid RouteId { get; private set; }

    public Guid VehicleId { get; private set; }

    public Guid? DriverId { get; private set; }

    public Guid SeatLayoutId { get; private set; }

    public TripType TripType { get; private set; }

    public VehicleType VehicleType { get; private set; }

    /// <summary>Calendar date of departure in Asia/Colombo.</summary>
    public DateOnly ServiceDate { get; private set; }

    public DateTime DepartureUtc { get; private set; }

    public DateTime ArrivalUtc { get; private set; }

    /// <summary>Full-route price per seat.</summary>
    public decimal SeatPrice { get; private set; }

    public string Currency { get; private set; }

    public int TotalSeats { get; private set; }

    public bool HasAirConditioning { get; private set; }

    public TripStatus Status { get; private set; }

    public string? CancellationReason { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>Prices for part of the route, for example Jaffna to Vavuniya.</summary>
    public IReadOnlyCollection<TripFare> Fares => _fares.AsReadOnly();

    public bool IsBookable(DateTime utcNow) => Status == TripStatus.Scheduled && DepartureUtc > utcNow;

    public static Trip Create(Guid id, Guid ownerId, Guid routeId, Guid vehicleId, Guid seatLayoutId, TripType tripType, DateOnly serviceDate, DateTime departureUtc, DateTime arrivalUtc, decimal seatPrice, int totalSeats, bool hasAc, VehicleType vehicleType, Guid? scheduleId = null, Guid? driverId = null)
    {
        if (arrivalUtc <= departureUtc)
        {
            throw new DomainException("trip.times", "Arrival must be after departure.");
        }

        if (seatPrice <= 0 || totalSeats <= 0)
        {
            throw new DomainException("trip.values", "Price and seat count must be positive.");
        }

        return new Trip(id)
        {
            ScheduleId = scheduleId,
            OwnerId = ownerId,
            RouteId = routeId,
            VehicleId = vehicleId,
            DriverId = driverId,
            SeatLayoutId = seatLayoutId,
            TripType = tripType,
            VehicleType = vehicleType,
            ServiceDate = serviceDate,
            DepartureUtc = DateTime.SpecifyKind(departureUtc, DateTimeKind.Utc),
            ArrivalUtc = DateTime.SpecifyKind(arrivalUtc, DateTimeKind.Utc),
            SeatPrice = decimal.Round(seatPrice, 2),
            TotalSeats = totalSeats,
            HasAirConditioning = hasAc,
            Status = TripStatus.Scheduled,
        };
    }

    public void SetFare(Guid fromStopId, Guid toStopId, decimal price)
    {
        if (price <= 0 || price > SeatPrice)
        {
            throw new DomainException("trip.fare", "A part-route fare must be positive and not more than the full fare.");
        }

        _fares.RemoveAll(fare => fare.FromStopId == fromStopId && fare.ToStopId == toStopId);
        _fares.Add(new TripFare(Id, fromStopId, toStopId, decimal.Round(price, 2)));
    }

    public void AssignDriver(Guid driverId) => DriverId = driverId;

    public void ChangePrice(decimal seatPrice)
    {
        EnsureNotFinished();
        if (seatPrice <= 0)
        {
            throw new DomainException("trip.values", "Price must be positive.");
        }

        SeatPrice = decimal.Round(seatPrice, 2);
    }

    public void StartBoarding() => Move(TripStatus.Scheduled, TripStatus.Boarding);

    public void Start()
    {
        EnsureNotFinished();
        Status = TripStatus.InProgress;
    }

    public void Complete() => Move(TripStatus.InProgress, TripStatus.Completed);

    public void Cancel(string reason)
    {
        EnsureNotFinished();
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("trip.cancel_reason", "Give a reason; it is sent to every passenger.");
        }

        Status = TripStatus.Cancelled;
        CancellationReason = reason.Trim();
    }

    private void Move(TripStatus from, TripStatus to)
    {
        if (Status != from)
        {
            throw new DomainException("trip.status", $"A {Status} trip cannot move to {to}.");
        }

        Status = to;
    }

    private void EnsureNotFinished()
    {
        if (Status is TripStatus.Completed or TripStatus.Cancelled)
        {
            throw new DomainException("trip.finished", "This trip is already finished or cancelled.");
        }
    }
}

/// <summary>Price for travelling only part of a trip's route.</summary>
public sealed class TripFare
{
    private TripFare()
    {
    }

    internal TripFare(Guid tripId, Guid fromStopId, Guid toStopId, decimal price)
    {
        TripId = tripId;
        FromStopId = fromStopId;
        ToStopId = toStopId;
        Price = price;
    }

    public Guid TripId { get; private set; }

    public Guid FromStopId { get; private set; }

    public Guid ToStopId { get; private set; }

    public decimal Price { get; private set; }
}
