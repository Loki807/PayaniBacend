using FluentValidation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Payment.Domain;

namespace Payani.Payment.Application.Admin;

public sealed record PaymentSettingsResponse(bool CashEnabled, bool PayHereEnabled, decimal CashLimitPerBooking, DateTime UpdatedAt, string? UpdatedBy, string PayHereMode);

public sealed record UpdatePaymentSettingsRequest(bool CashEnabled, bool PayHereEnabled, decimal CashLimitPerBooking);

public sealed record CommissionRateResponse(Guid Id, decimal Percent, TripType? TripType, Guid? OwnerId, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string? Notes, bool IsCurrent);

public sealed record CreateCommissionRateRequest(decimal Percent, DateOnly EffectiveFrom, TripType? TripType, Guid? OwnerId, string? Notes);

public sealed record EndCommissionRateRequest(DateOnly LastDay);

public sealed record PaymentListItem(
    Guid Id,
    Guid BookingId,
    string BookingReference,
    string OrderId,
    PaymentMethod Method,
    string Provider,
    decimal Amount,
    decimal RefundedAmount,
    string Currency,
    PaymentStatus Status,
    string? ProviderPaymentId,
    string? ProviderMethod,
    string? CardMasked,
    string? StatusMessage,
    DateTime CreatedAt,
    DateTime? CompletedAt);

public sealed record RefundListItem(
    Guid Id,
    Guid PaymentId,
    Guid BookingId,
    string BookingReference,
    decimal Amount,
    string Currency,
    string Reason,
    RefundStatus Status,
    int Attempts,
    string? ProviderRefundId,
    string? FailureReason,
    DateTime CreatedAt,
    DateTime? ProcessedAt);

public sealed record NotificationItem(Guid Id, string? ProviderPaymentId, int StatusCode, decimal? Amount, bool SignatureValid, DateTime ReceivedAt, DateTime? ProcessedAt, string? ProcessingError);

public sealed record PaymentDetail(PaymentListItem Payment, IReadOnlyList<RefundListItem> Refunds, IReadOnlyList<NotificationItem> Notifications);

public sealed record PaymentAdminSummary(decimal CollectedToday, int PaymentsToday, int FailedToday, decimal RefundedToday, int RefundsWaiting, int RefundsFailed, decimal CommissionToday, string Currency);

public sealed record LedgerEntryResponse(Guid Id, Guid OwnerId, LedgerEntryType EntryType, decimal Amount, string Currency, string Description, DateTime OccurredAt, Guid? BookingId, Guid? TripId, Guid? PayoutId);

/// <summary>An operator's ledger: positive is owed to the operator, negative is owed to Payani.</summary>
public sealed record OwnerBalanceResponse(Guid OwnerId, decimal Fares, decimal Commission, decimal Refunds, decimal CashCollected, decimal Adjustments, decimal Payouts, decimal Balance, string Currency);

internal sealed class UpdatePaymentSettingsRequestValidator : AbstractValidator<UpdatePaymentSettingsRequest>
{
    public UpdatePaymentSettingsRequestValidator()
    {
        RuleFor(request => request.CashLimitPerBooking).InclusiveBetween(0m, 1_000_000m);
        RuleFor(request => request).Must(request => request.CashEnabled || request.PayHereEnabled).WithName("PaymentMethods").WithMessage("At least one payment method must stay on.");
    }
}

internal sealed class CreateCommissionRateRequestValidator : AbstractValidator<CreateCommissionRateRequest>
{
    public CreateCommissionRateRequestValidator()
    {
        RuleFor(request => request.Percent).InclusiveBetween(0m, 50m).PrecisionScale(5, 2, ignoreTrailingZeros: true);
        RuleFor(request => request.Notes).MaximumLength(300);
        RuleFor(request => request.TripType).IsInEnum().When(request => request.TripType is not null);
    }
}
