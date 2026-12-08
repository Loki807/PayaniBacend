namespace Payani.Booking.Domain;

public enum BookingStatus
{
    /// <summary>Seats held, waiting for payment.</summary>
    Pending = 1,
    Confirmed = 2,
    Cancelled = 3,
    /// <summary>The hold ran out before payment.</summary>
    Expired = 4,
    Completed = 5,
}

public enum PaymentState
{
    Unpaid = 1,
    Paid = 2,
    CashDue = 3,
    CashCollected = 4,
    Refunded = 5,
    PartiallyRefunded = 6,
}

public enum PassengerStatus
{
    Booked = 1,
    Boarded = 2,
    NoShow = 3,
    Cancelled = 4,
}

public enum PassengerGender
{
    Unspecified = 0,
    Female = 1,
    Male = 2,
}

public enum InventoryStatus
{
    Open = 1,
    Closed = 2,
    Cancelled = 3,
    Departed = 4,
    Completed = 5,
}

public enum HireRequestStatus
{
    Open = 1,
    Quoted = 2,
    Accepted = 3,
    Cancelled = 4,
    Expired = 5,
}

public enum QuoteStatus
{
    Offered = 1,
    Accepted = 2,
    Declined = 3,
    Withdrawn = 4,
    Expired = 5,
}

public enum TransferDirection
{
    None = 0,
    FromAirport = 1,
    ToAirport = 2,
}

public enum ReviewStatus
{
    Published = 1,
    Hidden = 2,
}

public enum DiscountType
{
    Percent = 1,
    FixedAmount = 2,
}

public enum TicketCategory
{
    Complaint = 1,
    Refund = 2,
    LostItem = 3,
    BookingChange = 4,
    Other = 99,
}

public enum TicketStatus
{
    Open = 1,
    InProgress = 2,
    Resolved = 3,
    Closed = 4,
}

public enum TicketPriority
{
    Low = 1,
    Normal = 2,
    High = 3,
    Urgent = 4,
}
