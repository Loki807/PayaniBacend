using System.Security.Cryptography;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Domain;

/// <summary>
/// The QR e-ticket of one passenger. The QR holds the unguessable code; the driver app scans it at boarding.
/// </summary>
public sealed class Ticket : Entity
{
    private Ticket()
    {
        Code = string.Empty;
    }

    public Ticket(Guid bookingId, Guid passengerId, Guid tripId, DateTime issuedAtUtc)
        : base(Guid.NewGuid())
    {
        BookingId = bookingId;
        PassengerId = passengerId;
        TripId = tripId;
        Code = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        IssuedAt = issuedAtUtc;
    }

    public Guid BookingId { get; private set; }

    public Guid PassengerId { get; private set; }

    public Guid TripId { get; private set; }

    /// <summary>24 hex characters, unique.</summary>
    public string Code { get; private set; }

    public DateTime IssuedAt { get; private set; }

    public DateTime? ScannedAt { get; private set; }

    public Guid? ScannedByDriverId { get; private set; }

    public bool IsVoid { get; private set; }

    /// <summary>Text encoded in the QR code.</summary>
    public string QrPayload => $"payani:ticket:{Code}";

    public void Scan(Guid driverId, DateTime utcNow)
    {
        if (IsVoid)
        {
            throw new DomainException("ticket.void", "This ticket was cancelled.");
        }

        if (ScannedAt is not null)
        {
            throw new DomainException("ticket.already_scanned", $"This ticket was already scanned at {ScannedAt:HH:mm}.");
        }

        ScannedAt = utcNow;
        ScannedByDriverId = driverId;
    }

    public void Void() => IsVoid = true;
}
