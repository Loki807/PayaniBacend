namespace Payani.Booking.Application.Common;

/// <summary>Booking rules (section "Booking").</summary>
public sealed class BookingOptions
{
    public const string SectionName = "Booking";

    /// <summary>How long seats stay held while the customer fills in passengers and pays.</summary>
    public int HoldMinutes { get; set; } = 10;

    /// <summary>Most seats in one booking.</summary>
    public int MaxSeatsPerBooking { get; set; } = 10;

    /// <summary>
    /// Extra minutes a pending booking keeps its seats after the hold runs out, so a payment that completes at the
    /// last moment still confirms instead of being refunded.
    /// </summary>
    public int PaymentGraceMinutes { get; set; } = 2;
}
