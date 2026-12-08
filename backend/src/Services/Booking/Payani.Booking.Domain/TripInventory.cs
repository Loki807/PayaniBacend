using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Domain;

/// <summary>
/// Booking Service's own copy of a trip (filled from TripCreated / TripCancelled events), so it never reads TripDb.
/// The row version guards the seat count against two bookings confirming at the same moment.
/// </summary>
public sealed class TripInventory : AggregateRoot
{
    private TripInventory()
    {
        FromCity = string.Empty;
        ToCity = string.Empty;
        Currency = Money.Lkr;
    }

    public TripInventory(Guid tripId, Guid ownerId, Guid routeId, TripType tripType, string fromCity, string toCity, DateTime departureUtc, int totalSeats, decimal seatPrice, string currency)
        : base(tripId)
    {
        OwnerId = ownerId;
        RouteId = routeId;
        TripType = tripType;
        FromCity = fromCity;
        ToCity = toCity;
        DepartureUtc = departureUtc;
        TotalSeats = totalSeats;
        SeatPrice = seatPrice;
        Currency = currency;
        Status = InventoryStatus.Open;
    }

    public Guid TripId => Id;

    public Guid OwnerId { get; private set; }

    public Guid RouteId { get; private set; }

    public TripType TripType { get; private set; }

    public string FromCity { get; private set; }

    public string ToCity { get; private set; }

    public DateTime DepartureUtc { get; private set; }

    public int TotalSeats { get; private set; }

    public int BookedSeats { get; private set; }

    public decimal SeatPrice { get; private set; }

    public string Currency { get; private set; }

    public InventoryStatus Status { get; private set; }

    public int AvailableSeats => TotalSeats - BookedSeats;

    public void ReserveSeats(int count)
    {
        if (Status != InventoryStatus.Open)
        {
            throw new DomainException("inventory.closed", "This trip is not open for booking.");
        }

        if (count < 1 || count > AvailableSeats)
        {
            throw new DomainException("inventory.full", "Not enough seats are left on this trip.");
        }

        BookedSeats += count;
    }

    public void ReleaseSeats(int count) => BookedSeats = Math.Max(0, BookedSeats - count);

    public void UpdatePrice(decimal seatPrice) => SeatPrice = seatPrice;

    public void Cancel() => Status = InventoryStatus.Cancelled;

    public void MarkDeparted() => Status = InventoryStatus.Departed;

    public void MarkCompleted() => Status = InventoryStatus.Completed;
}
