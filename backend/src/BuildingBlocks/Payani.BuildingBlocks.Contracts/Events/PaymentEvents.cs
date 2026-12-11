namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>PayHere (or cash collection) succeeded for a booking. Published by Payment Service.</summary>
public sealed record PaymentSucceeded(
    Guid PaymentId,
    Guid BookingId,
    decimal Amount,
    string Currency,
    string Provider,
    string ProviderReference) : IntegrationEvent;

/// <summary>The payment failed, was cancelled or charged back. Booking Service releases the seats.</summary>
public sealed record PaymentFailed(
    Guid PaymentId,
    Guid BookingId,
    string Provider,
    string Reason) : IntegrationEvent;

/// <summary>A refund was issued for a cancelled booking.</summary>
public sealed record RefundIssued(
    Guid RefundId,
    Guid PaymentId,
    Guid BookingId,
    decimal Amount,
    string Currency,
    string ProviderReference) : IntegrationEvent;

/// <summary>
/// An admin changed which payment methods are allowed. Booking Service keeps a copy, so it can refuse cash bookings
/// without calling Payment Service.
/// </summary>
public sealed record PaymentSettingsChanged(
    bool CashEnabled,
    bool PayHereEnabled,
    decimal CashLimitPerBooking) : IntegrationEvent;

/// <summary>
/// The commission Payani keeps on a booking changed: set when the booking is confirmed, lowered when a cancellation
/// returns part of it to the operator. Published by Payment Service for Reporting Service.
/// </summary>
public sealed record BookingCommissionChanged(
    Guid BookingId,
    Guid OwnerId,
    decimal CommissionAmount,
    string Currency) : IntegrationEvent;

/// <summary>Finance marked a weekly payout as sent to the owner's bank. Notification Service tells the owner.</summary>
public sealed record PayoutPaid(
    Guid PayoutId,
    Guid OwnerId,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    decimal NetAmount,
    string Currency,
    string BankReference) : IntegrationEvent;
