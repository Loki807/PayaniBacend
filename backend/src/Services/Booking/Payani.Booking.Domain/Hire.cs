using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Domain;

/// <summary>
/// A customer's request for a private van or an airport transfer. Owners answer with quotes; the customer accepts one
/// and pays, which creates a booking.
/// </summary>
public sealed class HireRequest : AggregateRoot
{
    private readonly List<HireQuote> _quotes = [];

    private HireRequest()
    {
        PickupAddress = string.Empty;
        DropAddress = string.Empty;
        ContactName = string.Empty;
        ContactPhone = string.Empty;
    }

    public HireRequest(Guid customerUserId, TripType tripType, TransferDirection direction, string pickupAddress, decimal? pickupLatitude, decimal? pickupLongitude, string dropAddress, Guid? airportStopId, string? flightNumber, DateTime pickupAtUtc, int passengerCount, int luggageCount, VehicleType vehicleType, bool needsAc, string contactName, string contactPhone, string? notes, DateTime utcNow)
        : base(Guid.NewGuid())
    {
        if (tripType is not (TripType.PrivateHire or TripType.AirportTransfer))
        {
            throw new DomainException("hire.type", "Hire requests are for private hires and airport transfers.");
        }

        if (tripType == TripType.AirportTransfer && (airportStopId is null || direction == TransferDirection.None))
        {
            throw new DomainException("hire.airport", "Choose the airport and whether you are going to or coming from it.");
        }

        if (pickupAtUtc <= utcNow.AddHours(2))
        {
            throw new DomainException("hire.too_soon", "Book at least 2 hours before pickup.");
        }

        if (passengerCount is < 1 or > 60)
        {
            throw new DomainException("hire.passengers", "Passenger count must be between 1 and 60.");
        }

        CustomerUserId = customerUserId;
        TripType = tripType;
        Direction = direction;
        PickupAddress = pickupAddress.Trim();
        PickupLatitude = pickupLatitude;
        PickupLongitude = pickupLongitude;
        DropAddress = dropAddress.Trim();
        AirportStopId = airportStopId;
        FlightNumber = string.IsNullOrWhiteSpace(flightNumber) ? null : flightNumber.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        PickupAtUtc = pickupAtUtc;
        PassengerCount = passengerCount;
        LuggageCount = luggageCount;
        VehicleType = vehicleType;
        NeedsAirConditioning = needsAc;
        ContactName = contactName.Trim();
        ContactPhone = contactPhone.Trim();
        Notes = notes;
        Status = HireRequestStatus.Open;
        ExpiresAt = pickupAtUtc.AddHours(-1);
    }

    public Guid CustomerUserId { get; private set; }

    public TripType TripType { get; private set; }

    public TransferDirection Direction { get; private set; }

    public string PickupAddress { get; private set; }

    public decimal? PickupLatitude { get; private set; }

    public decimal? PickupLongitude { get; private set; }

    public string DropAddress { get; private set; }

    public Guid? AirportStopId { get; private set; }

    /// <summary>For airport pickups the driver tracks the flight, for example UL122.</summary>
    public string? FlightNumber { get; private set; }

    public DateTime PickupAtUtc { get; private set; }

    public int PassengerCount { get; private set; }

    public int LuggageCount { get; private set; }

    public VehicleType VehicleType { get; private set; }

    public bool NeedsAirConditioning { get; private set; }

    public string ContactName { get; private set; }

    public string ContactPhone { get; private set; }

    public string? Notes { get; private set; }

    public HireRequestStatus Status { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public Guid? AcceptedQuoteId { get; private set; }

    public Guid? BookingId { get; private set; }

    public IReadOnlyCollection<HireQuote> Quotes => _quotes.AsReadOnly();

    /// <summary>
    /// Adds an owner's price. <paramref name="vehicleId"/> is null for a fixed airport price, where the owner sends
    /// whichever suitable vehicle is free on the day.
    /// </summary>
    public HireQuote AddQuote(Guid ownerId, string operatorName, Guid? vehicleId, string? vehicleDescription, decimal price, string? message, DateTime validUntilUtc, bool isFixedPrice)
    {
        if (Status is not (HireRequestStatus.Open or HireRequestStatus.Quoted))
        {
            throw new DomainException("hire.closed", "This request is no longer taking quotes.");
        }

        if (_quotes.Any(quote => quote.OwnerId == ownerId && quote.Status == QuoteStatus.Offered))
        {
            throw new DomainException("hire.already_quoted", "You already sent a quote. Withdraw it to send a new one.");
        }

        var quote = new HireQuote(Id, ownerId, operatorName, vehicleId, vehicleDescription, price, message, validUntilUtc, isFixedPrice);
        _quotes.Add(quote);
        Status = HireRequestStatus.Quoted;
        return quote;
    }

    public HireQuote Accept(Guid quoteId, DateTime utcNow)
    {
        var quote = _quotes.SingleOrDefault(candidate => candidate.Id == quoteId)
            ?? throw new DomainException("hire.quote_not_found", "Quote was not found.");
        if (quote.Status != QuoteStatus.Offered || quote.ValidUntil < utcNow)
        {
            throw new DomainException("hire.quote_not_valid", "This quote is no longer valid.");
        }

        quote.MarkAccepted();
        foreach (var other in _quotes.Where(candidate => candidate.Id != quoteId && candidate.Status == QuoteStatus.Offered))
        {
            other.Decline();
        }

        AcceptedQuoteId = quoteId;
        Status = HireRequestStatus.Accepted;
        return quote;
    }

    public void AttachBooking(Guid bookingId) => BookingId = bookingId;

    /// <summary>The owner takes back their quote; with no quote left the request is open again.</summary>
    public void WithdrawQuote(Guid quoteId)
    {
        var quote = _quotes.SingleOrDefault(candidate => candidate.Id == quoteId)
            ?? throw new DomainException("hire.quote_not_found", "Quote was not found.");
        quote.Withdraw();
        if (Status == HireRequestStatus.Quoted && _quotes.All(candidate => candidate.Status != QuoteStatus.Offered))
        {
            Status = HireRequestStatus.Open;
        }
    }

    /// <summary>The booking made from the accepted quote was cancelled or never paid: the request is closed.</summary>
    public void BookingEnded()
    {
        if (Status == HireRequestStatus.Accepted)
        {
            Status = HireRequestStatus.Cancelled;
        }
    }

    public void Cancel()
    {
        if (Status is HireRequestStatus.Accepted)
        {
            throw new DomainException("hire.accepted", "Cancel the booking instead.");
        }

        Status = HireRequestStatus.Cancelled;
    }

    public void Expire()
    {
        if (Status is HireRequestStatus.Open or HireRequestStatus.Quoted)
        {
            Status = HireRequestStatus.Expired;
            foreach (var quote in _quotes.Where(candidate => candidate.Status == QuoteStatus.Offered))
            {
                quote.MarkExpired();
            }
        }
    }
}

/// <summary>An owner's price for a hire request.</summary>
public sealed class HireQuote : AuditableEntity
{
    private HireQuote()
    {
        Currency = Money.Lkr;
        OperatorName = string.Empty;
    }

    internal HireQuote(Guid hireRequestId, Guid ownerId, string operatorName, Guid? vehicleId, string? vehicleDescription, decimal price, string? message, DateTime validUntil, bool isFixedPrice)
        : base(Guid.NewGuid())
    {
        if (price <= 0)
        {
            throw new DomainException("quote.price", "The quote must be more than zero.");
        }

        HireRequestId = hireRequestId;
        OwnerId = ownerId;
        OperatorName = operatorName.Trim();
        VehicleId = vehicleId;
        VehicleDescription = vehicleDescription?.Trim();
        Price = decimal.Round(price, 2);
        Currency = Money.Lkr;
        Message = message;
        ValidUntil = validUntil;
        IsFixedPrice = isFixedPrice;
        Status = QuoteStatus.Offered;
    }

    public Guid HireRequestId { get; private set; }

    public Guid OwnerId { get; private set; }

    /// <summary>Business name of the owner, shown to the customer with the quote.</summary>
    public string OperatorName { get; private set; }

    /// <summary>The vehicle offered; null for a fixed airport price.</summary>
    public Guid? VehicleId { get; private set; }

    /// <summary>For example "Toyota KDH High Roof, 14 seats, A/C".</summary>
    public string? VehicleDescription { get; private set; }

    public decimal Price { get; private set; }

    public string Currency { get; private set; }

    public string? Message { get; private set; }

    public DateTime ValidUntil { get; private set; }

    /// <summary>True when the price came from the owner's fixed airport transfer rate.</summary>
    public bool IsFixedPrice { get; private set; }

    public QuoteStatus Status { get; private set; }

    internal void Withdraw()
    {
        if (Status == QuoteStatus.Offered)
        {
            Status = QuoteStatus.Withdrawn;
        }
    }

    internal void MarkAccepted() => Status = QuoteStatus.Accepted;

    internal void Decline() => Status = QuoteStatus.Declined;

    internal void MarkExpired() => Status = QuoteStatus.Expired;
}
