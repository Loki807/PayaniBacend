using Payani.Booking.Domain;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.Application.Fleet;

/// <summary>One traveller on the driver's passenger list.</summary>
public sealed record ManifestPassenger(
    Guid PassengerId,
    Guid BookingId,
    string BookingReference,
    string FullName,
    string PhoneNumber,
    PassengerGender Gender,
    string? SeatNumber,
    PassengerStatus Status,
    DateTime? BoardedAt,
    string? FromStopName,
    string? ToStopName,
    string? PickupPointName,
    string? PickupAddress,
    string? FlightNumber,
    PaymentMethod PaymentMethod,
    PaymentState PaymentState,
    decimal CashDue,
    string ContactName,
    string ContactPhone);

/// <summary>The passenger list of a trip (or a hire job) with the counts the driver needs at a glance.</summary>
public sealed record TripManifest(
    Guid TripId,
    int Passengers,
    int Boarded,
    int NoShow,
    int Waiting,
    decimal CashToCollect,
    string Currency,
    IReadOnlyList<ManifestPassenger> Items);

/// <summary>A QR code read by the driver app: the full "payani:ticket:CODE" text or just the code.</summary>
public sealed record ScanTicketRequest(string Code);

/// <summary>Who boarded, and how much cash to take from them when the booking is cash to the driver.</summary>
public sealed record ScanResult(ManifestPassenger Passenger, decimal CashDue, int OtherPassengersOnBooking);
