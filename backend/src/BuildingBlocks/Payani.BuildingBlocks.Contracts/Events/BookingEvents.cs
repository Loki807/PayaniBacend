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
    DateTime HoldExpiresAtUtc,
    TripType TripType,
    DateTime DepartureUtc,
    decimal SeatSubtotal,
    decimal DiscountAmount,
    string ContactName,
    string ContactPhone,
    string? ContactEmail,
    string LanguageCode) : IntegrationEvent;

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
    string LanguageCode,
    PaymentMethod PaymentMethod,
    string FromStopName,
    string ToStopName,
    IReadOnlyList<string> TicketCodes,
    string? ContactEmail = null,
    BookingFigures? Figures = null) : IntegrationEvent;

/// <summary>
/// The money and route of a confirmed booking, for Reporting Service. RouteId is null for private hires and airport
/// transfers; RouteName is in the booking's language.
/// </summary>
public sealed record BookingFigures(
    TripType TripType,
    Guid? RouteId,
    string? RouteName,
    string? OperatorName,
    int PassengerCount,
    decimal SeatSubtotal,
    decimal BookingFee,
    decimal DiscountAmount);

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

/// <summary>
/// The cash for a cash-to-driver booking was collected (by the driver or the office). Payment Service records it
/// on the operator's ledger, because the operator now holds Payani's commission and booking fee.
/// </summary>
public sealed record BookingCashCollected(
    Guid BookingId,
    Guid OwnerId,
    decimal Amount,
    string Currency,
    DateTime CollectedAtUtc) : IntegrationEvent;

/// <summary>
/// An owner answered a private hire or airport transfer request with a price. Published by Booking Service so
/// Notification Service can tell the customer (push) that a quote is waiting.
/// </summary>
public sealed record HireQuoteReceived(
    Guid HireRequestId,
    Guid QuoteId,
    Guid CustomerUserId,
    string OperatorName,
    decimal Price,
    string Currency,
    DateTime ValidUntilUtc) : IntegrationEvent;
