using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Reporting.Domain;

/// <summary>
/// One row per confirmed booking, built from integration events (BookingConfirmed, BookingCancelled, PaymentSucceeded,
/// RefundCompleted). Reporting never reads other services' databases; this read model is its own copy.
/// </summary>
public sealed class BookingFact : Entity
{
    private BookingFact()
    {
    }

    public BookingFact(Guid bookingId, string reference, Guid tripId, Guid? routeId, Guid ownerId, TripType tripType, PaymentMethod paymentMethod, DateOnly travelDate, DateTime bookedAtUtc, int seatCount, decimal fareAmount, decimal bookingFee, decimal discount, decimal commission)
        : base(bookingId)
    {
        Reference = reference;
        TripId = tripId;
        RouteId = routeId;
        OwnerId = ownerId;
        TripType = tripType;
        PaymentMethod = paymentMethod;
        TravelDate = travelDate;
        BookedAt = bookedAtUtc;
        BookedDate = DateOnly.FromDateTime(SriLankaTime.ToLocal(bookedAtUtc));
        SeatCount = seatCount;
        FareAmount = fareAmount;
        BookingFee = bookingFee;
        Discount = discount;
        Commission = commission;
    }

    public string Reference { get; private set; } = string.Empty;

    public Guid TripId { get; private set; }

    public Guid? RouteId { get; private set; }

    public Guid OwnerId { get; private set; }

    public TripType TripType { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public DateOnly TravelDate { get; private set; }

    public DateTime BookedAt { get; private set; }

    /// <summary>Sri Lanka calendar date of the booking, for daily grouping.</summary>
    public DateOnly BookedDate { get; private set; }

    public int SeatCount { get; private set; }

    public decimal FareAmount { get; private set; }

    public decimal BookingFee { get; private set; }

    public decimal Discount { get; private set; }

    public decimal Commission { get; private set; }

    public decimal TotalPaid => FareAmount + BookingFee - Discount;

    public bool IsCancelled { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public decimal RefundAmount { get; private set; }

    public void MarkCancelled(DateTime utcNow)
    {
        IsCancelled = true;
        CancelledAt ??= utcNow;
    }

    public void AddRefund(decimal amount) => RefundAmount += amount;
}

/// <summary>Pre-computed totals per Sri Lanka date, owner and trip type, rebuilt nightly by a Hangfire job.</summary>
public sealed class DailySalesSummary : Entity
{
    private DailySalesSummary()
    {
    }

    public DailySalesSummary(DateOnly date, Guid ownerId, TripType tripType)
        : base(Guid.NewGuid())
    {
        Date = date;
        OwnerId = ownerId;
        TripType = tripType;
    }

    public DateOnly Date { get; private set; }

    public Guid OwnerId { get; private set; }

    public TripType TripType { get; private set; }

    public int Bookings { get; private set; }

    public int Seats { get; private set; }

    public int Cancellations { get; private set; }

    public decimal GrossFare { get; private set; }

    public decimal BookingFees { get; private set; }

    public decimal Discounts { get; private set; }

    public decimal Commission { get; private set; }

    public decimal Refunds { get; private set; }

    public decimal OnlineAmount { get; private set; }

    public decimal CashAmount { get; private set; }

    public decimal NetToOwner => GrossFare - Commission - Refunds;

    public DateTime CalculatedAt { get; private set; }

    public void Recalculate(IEnumerable<BookingFact> facts, DateTime utcNow)
    {
        var list = facts.ToList();
        var kept = list.Where(fact => !fact.IsCancelled).ToList();
        Bookings = kept.Count;
        Seats = kept.Sum(fact => fact.SeatCount);
        Cancellations = list.Count - kept.Count;
        GrossFare = list.Sum(fact => fact.FareAmount);
        BookingFees = list.Sum(fact => fact.BookingFee);
        Discounts = list.Sum(fact => fact.Discount);
        Commission = kept.Sum(fact => fact.Commission);
        Refunds = list.Sum(fact => fact.RefundAmount);
        OnlineAmount = list.Where(fact => fact.PaymentMethod == PaymentMethod.PayHere).Sum(fact => fact.TotalPaid);
        CashAmount = list.Where(fact => fact.PaymentMethod == PaymentMethod.CashToDriver).Sum(fact => fact.TotalPaid);
        CalculatedAt = utcNow;
    }
}
