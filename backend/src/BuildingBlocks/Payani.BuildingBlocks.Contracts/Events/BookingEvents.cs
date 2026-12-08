using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>Seats were held in Redis for a customer (10 minutes by default). Published by Booking Service.</summary>
public sealed record SeatsHeld(
    Guid HoldId,
    Guid TripId,
    Guid CustomerUserId,
    IReadOnlyList<string> SeatNumbers,
    DateTime ExpiresAtUtc) : IntegrationEvent;

/// <summary>A pending booking was created and is waiting for payment. Starts the booking saga.</summary>
public sealed record BookingCreated(
    Guid BookingId,
    string BookingReference,
    Guid TripId,
    Guid OwnerId,
    Guid PayerUserId,
    IReadOnlyList<string> SeatNumbers,
    decimal TotalAmount,
    decimal BookingFee,
    string Currency,
    PaymentMethod PaymentMethod,
    DateTime HoldExpiresAtUtc) : IntegrationEvent;

/// <summary>Payment was received (or cash was accepted) and the seats are now the customer's.</summary>
public sealed record BookingConfirmed(
    Guid BookingId,
    string BookingReference,
    Guid TripId,
    Guid OwnerId,
    Guid PayerUserId,
    string PassengerName,
    string PassengerPhone,
    IReadOnlyList<string> SeatNumbers,
    DateTime DepartureUtc,
    decimal TotalAmount,
    string Currency,
    string LanguageCode) : IntegrationEvent;

/// <summary>A booking was cancelled by the customer, an admin, a failed payment or an expired hold.</summary>
public sealed record BookingCancelled(
    Guid BookingId,
    string BookingReference,
    Guid TripId,
    Guid PayerUserId,
    IReadOnlyList<string> SeatNumbers,
    string Reason,
    decimal RefundAmount,
    string Currency) : IntegrationEvent;
