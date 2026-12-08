using System.Security.Cryptography;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Domain;

/// <summary>
/// A customer's booking of one or more seats on a trip, or of a private/airport hire. The payer (who signs in and
/// pays, possibly from abroad) can differ from the passengers who travel.
/// </summary>
public sealed class Booking : AggregateRoot
{
    private const string ReferenceAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly List<BookingPassenger> _passengers = [];
    private readonly List<BookedSeat> _seats = [];

    private Booking()
    {
        Reference = string.Empty;
        ContactName = string.Empty;
        ContactPhone = string.Empty;
        LanguageCode = "en";
        Currency = Money.Lkr;
    }

    private Booking(Guid id)
        : base(id)
    {
        Reference = NewReference();
        ContactName = string.Empty;
        ContactPhone = string.Empty;
        LanguageCode = "en";
        Currency = Money.Lkr;
    }

    /// <summary>Short code printed on the ticket and given to support, for example PY-7KQ9M2XA.</summary>
    public string Reference { get; private set; }

    public Guid TripId { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid? HireRequestId { get; private set; }

    /// <summary>Identity user who made and paid for the booking.</summary>
    public Guid PayerUserId { get; private set; }

    public TripType TripType { get; private set; }

    public BookingStatus Status { get; private set; }

    public PaymentMethod PaymentMethod { get; private set; }

    public PaymentState PaymentState { get; private set; }

    public decimal SeatSubtotal { get; private set; }

    public decimal BookingFee { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public decimal TotalAmount { get; private set; }

    public string Currency { get; private set; }

    public string? PromoCode { get; private set; }

    public Guid? HoldId { get; private set; }

    public DateTime? HoldExpiresAt { get; private set; }

    public Guid? PickupPointId { get; private set; }

    public Guid? DropPointId { get; private set; }

    /// <summary>Door pickup address for private and airport hires.</summary>
    public string? PickupAddress { get; private set; }

    public string? FlightNumber { get; private set; }

    public DateTime DepartureUtc { get; private set; }

    /// <summary>Payer contact details (may be abroad).</summary>
    public string ContactName { get; private set; }

    public string ContactPhone { get; private set; }

    public string? ContactEmail { get; private set; }

    /// <summary>True when the payer books for someone else, for example a diaspora user booking for parents.</summary>
    public bool IsForSomeoneElse { get; private set; }

    public string LanguageCode { get; private set; }

    public DateTime? ConfirmedAt { get; private set; }

    public DateTime? CancelledAt { get; private set; }

    public Guid? CancelledBy { get; private set; }

    public string? CancellationReason { get; private set; }

    public decimal RefundAmount { get; private set; }

    public IReadOnlyCollection<BookingPassenger> Passengers => _passengers.AsReadOnly();

    public IReadOnlyCollection<BookedSeat> Seats => _seats.AsReadOnly();

    public static Booking CreatePending(
        Guid tripId,
        Guid ownerId,
        Guid payerUserId,
        TripType tripType,
        DateTime departureUtc,
        PaymentMethod paymentMethod,
        BookingContact contact,
        IReadOnlyList<PassengerSeat> passengers,
        decimal seatPrice,
        decimal bookingFeePerSeat,
        Guid? holdId,
        DateTime? holdExpiresAt,
        Guid? pickupPointId = null,
        Guid? dropPointId = null)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(passengers);
        if (passengers.Count == 0)
        {
            throw new DomainException("booking.no_passengers", "Add at least one passenger.");
        }

        var seatNumbers = passengers.Where(passenger => passenger.SeatNumber is not null).Select(passenger => passenger.SeatNumber!.ToUpperInvariant()).ToList();
        if (seatNumbers.Count != seatNumbers.Distinct().Count())
        {
            throw new DomainException("booking.duplicate_seat", "Each passenger needs a different seat.");
        }

        var booking = new Booking(Guid.NewGuid())
        {
            TripId = tripId,
            OwnerId = ownerId,
            PayerUserId = payerUserId,
            TripType = tripType,
            DepartureUtc = departureUtc,
            PaymentMethod = paymentMethod,
            PaymentState = paymentMethod == PaymentMethod.CashToDriver ? PaymentState.CashDue : PaymentState.Unpaid,
            Status = BookingStatus.Pending,
            ContactName = contact.Name.Trim(),
            ContactPhone = contact.Phone.Trim(),
            ContactEmail = contact.Email,
            IsForSomeoneElse = contact.IsForSomeoneElse,
            LanguageCode = contact.LanguageCode,
            HoldId = holdId,
            HoldExpiresAt = holdExpiresAt,
            PickupPointId = pickupPointId,
            DropPointId = dropPointId,
        };

        foreach (var passenger in passengers)
        {
            booking._passengers.Add(new BookingPassenger(booking.Id, passenger));
            if (passenger.SeatNumber is not null)
            {
                booking._seats.Add(new BookedSeat(tripId, booking.Id, passenger.SeatNumber.ToUpperInvariant()));
            }
        }

        booking.SeatSubtotal = decimal.Round(seatPrice * passengers.Count, 2);
        booking.BookingFee = decimal.Round(bookingFeePerSeat * passengers.Count, 2);
        booking.TotalAmount = booking.SeatSubtotal + booking.BookingFee;
        return booking;
    }

    /// <summary>Private or airport hire created from an accepted quote: one price for the whole vehicle.</summary>
    public static Booking CreateForHire(HireRequest request, HireQuote quote, PaymentMethod paymentMethod, BookingContact contact, IReadOnlyList<PassengerSeat> passengers)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(quote);
        var booking = CreatePending(quote.Id, quote.OwnerId, request.CustomerUserId, request.TripType, request.PickupAtUtc, paymentMethod, contact, passengers, 0m, 0m, null, null);
        booking.HireRequestId = request.Id;
        booking.PickupAddress = request.PickupAddress;
        booking.FlightNumber = request.FlightNumber;
        booking.SeatSubtotal = quote.Price;
        booking.TotalAmount = quote.Price;
        booking._seats.Clear();
        return booking;
    }

    public void ApplyDiscount(string promoCode, decimal discount)
    {
        EnsureStatus(BookingStatus.Pending);
        if (discount < 0 || discount > SeatSubtotal)
        {
            throw new DomainException("booking.discount", "The discount is not valid for this booking.");
        }

        PromoCode = promoCode.ToUpperInvariant();
        DiscountAmount = decimal.Round(discount, 2);
        TotalAmount = SeatSubtotal + BookingFee - DiscountAmount;
    }

    public void Confirm(DateTime utcNow, bool paid)
    {
        EnsureStatus(BookingStatus.Pending);
        Status = BookingStatus.Confirmed;
        ConfirmedAt = utcNow;
        PaymentState = paid ? PaymentState.Paid : PaymentState.CashDue;
        HoldId = null;
        HoldExpiresAt = null;
    }

    public void Expire()
    {
        EnsureStatus(BookingStatus.Pending);
        Status = BookingStatus.Expired;
        ReleaseSeats();
    }

    public void Cancel(Guid? cancelledBy, string reason, decimal refundAmount, DateTime utcNow)
    {
        if (Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
        {
            throw new DomainException("booking.not_cancellable", "This booking can no longer be cancelled.");
        }

        if (refundAmount < 0 || refundAmount > TotalAmount)
        {
            throw new DomainException("booking.refund", "Refund must be between 0 and the amount paid.");
        }

        Status = BookingStatus.Cancelled;
        CancelledAt = utcNow;
        CancelledBy = cancelledBy;
        CancellationReason = reason;
        RefundAmount = refundAmount;
        if (PaymentState == PaymentState.Paid && refundAmount > 0)
        {
            PaymentState = refundAmount == TotalAmount ? PaymentState.Refunded : PaymentState.PartiallyRefunded;
        }

        foreach (var passenger in _passengers)
        {
            passenger.Cancel();
        }

        ReleaseSeats();
    }

    public void MarkCashCollected()
    {
        if (PaymentMethod != PaymentMethod.CashToDriver)
        {
            throw new DomainException("booking.not_cash", "This booking is not paid in cash.");
        }

        PaymentState = PaymentState.CashCollected;
    }

    public void Complete()
    {
        EnsureStatus(BookingStatus.Confirmed);
        Status = BookingStatus.Completed;
    }

    private void ReleaseSeats()
    {
        foreach (var seat in _seats)
        {
            seat.Release();
        }
    }

    private void EnsureStatus(BookingStatus expected)
    {
        if (Status != expected)
        {
            throw new DomainException("booking.status", $"The booking is {Status}, not {expected}.");
        }
    }

    private static string NewReference()
    {
        Span<char> code = stackalloc char[8];
        for (var i = 0; i < code.Length; i++)
        {
            code[i] = ReferenceAlphabet[RandomNumberGenerator.GetInt32(ReferenceAlphabet.Length)];
        }

        return $"PY-{new string(code)}";
    }
}

public sealed record BookingContact(string Name, string Phone, string? Email, bool IsForSomeoneElse, string LanguageCode);

public sealed record PassengerSeat(string FullName, string PhoneNumber, PassengerGender Gender, string? SeatNumber, string? IdentityNumber = null);

/// <summary>A person travelling on a booking.</summary>
public sealed class BookingPassenger : AuditableEntity
{
    private BookingPassenger()
    {
        FullName = string.Empty;
        PhoneNumber = string.Empty;
    }

    internal BookingPassenger(Guid bookingId, PassengerSeat details)
        : base(Guid.NewGuid())
    {
        BookingId = bookingId;
        FullName = details.FullName.Trim();
        PhoneNumber = details.PhoneNumber.Trim();
        Gender = details.Gender;
        SeatNumber = details.SeatNumber?.ToUpperInvariant();
        IdentityNumber = details.IdentityNumber;
        Status = PassengerStatus.Booked;
    }

    public Guid BookingId { get; private set; }

    public string FullName { get; private set; }

    public string PhoneNumber { get; private set; }

    public PassengerGender Gender { get; private set; }

    public string? IdentityNumber { get; private set; }

    public string? SeatNumber { get; private set; }

    public PassengerStatus Status { get; private set; }

    public DateTime? BoardedAt { get; private set; }

    public void Board(DateTime utcNow)
    {
        if (Status != PassengerStatus.Booked)
        {
            throw new DomainException("passenger.not_booked", $"Passenger is {Status}.");
        }

        Status = PassengerStatus.Boarded;
        BoardedAt = utcNow;
    }

    public void MarkNoShow()
    {
        if (Status == PassengerStatus.Booked)
        {
            Status = PassengerStatus.NoShow;
        }
    }

    internal void Cancel()
    {
        if (Status == PassengerStatus.Booked)
        {
            Status = PassengerStatus.Cancelled;
        }
    }
}

/// <summary>
/// A seat taken on a trip. A unique index on (TripId, SeatNumber) for active rows is the database's last line of
/// defence against double booking.
/// </summary>
public sealed class BookedSeat
{
    private BookedSeat()
    {
        SeatNumber = string.Empty;
    }

    internal BookedSeat(Guid tripId, Guid bookingId, string seatNumber)
    {
        Id = Guid.NewGuid();
        TripId = tripId;
        BookingId = bookingId;
        SeatNumber = seatNumber;
        IsActive = true;
    }

    public Guid Id { get; private set; }

    public Guid TripId { get; private set; }

    public Guid BookingId { get; private set; }

    public string SeatNumber { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime? ReleasedAt { get; private set; }

    internal void Release()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        ReleasedAt = DateTime.UtcNow;
    }
}
