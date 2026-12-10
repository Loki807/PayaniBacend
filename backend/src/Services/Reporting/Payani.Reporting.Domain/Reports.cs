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

    public BookingFact(Guid bookingId, string reference, Guid tripId, Guid? routeId, Guid ownerId, TripType tripType, PaymentMethod paymentMethod, DateOnly travelDate, DateTime bookedAtUtc, int seatCount, decimal fareAmount, decimal bookingFee, decimal discount, decimal commission, string? routeName = null, string? operatorName = null)
        : base(bookingId)
    {
        Reference = reference;
        TripId = tripId;
        RouteId = routeId;
        RouteName = routeName;
        OperatorName = operatorName;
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
        UpdatePlatformRevenue();
    }

    public string Reference { get; private set; } = string.Empty;

    public Guid TripId { get; private set; }

    public Guid? RouteId { get; private set; }

    /// <summary>Route name in the booking's language, or "pickup → drop" for a hire. Shown when no route name is known.</summary>
    public string? RouteName { get; private set; }

    public string? OperatorName { get; private set; }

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

    /// <summary>
    /// What Payani keeps: commission, plus the booking fee unless it was refunded, less the promo discount Payani
    /// funds. Kept as a column so reports can sum it in SQL.
    /// </summary>
    public decimal PlatformRevenue { get; private set; }

    public void MarkCancelled(DateTime utcNow)
    {
        IsCancelled = true;
        CancelledAt ??= utcNow;
    }

    public void AddRefund(decimal amount)
    {
        RefundAmount += amount;
        UpdatePlatformRevenue();
    }

    /// <summary>Payment Service's latest figure for the commission kept on this booking.</summary>
    public void SetCommission(decimal amount)
    {
        Commission = amount;
        UpdatePlatformRevenue();
    }

    private void UpdatePlatformRevenue()
    {
        // A refund beyond the fare paid came out of the booking fee (trip cancelled: everything back).
        var farePaid = FareAmount - Discount;
        var feeRefunded = Math.Clamp(RefundAmount - Math.Max(farePaid, 0m), 0m, BookingFee);
        PlatformRevenue = Commission + BookingFee - feeRefunded - Discount;
    }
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

    public decimal PlatformRevenue { get; private set; }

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
        Commission = list.Sum(fact => fact.Commission);
        Refunds = list.Sum(fact => fact.RefundAmount);
        OnlineAmount = list.Where(fact => fact.PaymentMethod == PaymentMethod.PayHere).Sum(fact => fact.TotalPaid);
        CashAmount = list.Where(fact => fact.PaymentMethod == PaymentMethod.CashToDriver).Sum(fact => fact.TotalPaid);
        PlatformRevenue = list.Sum(fact => fact.PlatformRevenue);
        CalculatedAt = utcNow;
    }
}

/// <summary>A commission figure that arrived before its booking's fact; applied when the fact is created.</summary>
public sealed class PendingCommission
{
    private PendingCommission()
    {
    }

    public PendingCommission(Guid bookingId, decimal amount, DateTime receivedAtUtc)
    {
        BookingId = bookingId;
        Amount = amount;
        ReceivedAt = receivedAtUtc;
    }

    public Guid BookingId { get; private set; }

    public decimal Amount { get; private set; }

    public DateTime ReceivedAt { get; private set; }

    public void Update(decimal amount, DateTime utcNow)
    {
        Amount = amount;
        ReceivedAt = utcNow;
    }
}

/// <summary>A route's English name, from Trip Service's TripCreated events, for the top-routes report.</summary>
public sealed class ReportRoute
{
    private ReportRoute()
    {
    }

    public ReportRoute(Guid routeId, string fromCity, string toCity)
    {
        RouteId = routeId;
        Rename(fromCity, toCity);
    }

    public Guid RouteId { get; private set; }

    public string FromCity { get; private set; } = string.Empty;

    public string ToCity { get; private set; } = string.Empty;

    public string Name => $"{FromCity} → {ToCity}";

    public void Rename(string fromCity, string toCity)
    {
        FromCity = fromCity;
        ToCity = toCity;
    }
}
