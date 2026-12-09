using FluentValidation;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.Application.Admin;

/// <summary>Filters for the admin booking list. Dates are Sri Lanka calendar days of departure.</summary>
public sealed record AdminBookingFilter(
    string? Search,
    BookingStatus? Status,
    PaymentState? PaymentState,
    PaymentMethod? PaymentMethod,
    TripType? TripType,
    Guid? TripId,
    DateOnly? DepartureFrom,
    DateOnly? DepartureTo);

public sealed record AdminBookingListItem(
    Guid Id,
    string Reference,
    Guid TripId,
    BookingStatus Status,
    PaymentState PaymentState,
    PaymentMethod PaymentMethod,
    TripType TripType,
    string? RouteName,
    string? OperatorName,
    string? FromStopName,
    string? ToStopName,
    DateTime DepartureUtc,
    DateTimeOffset DepartureLocal,
    string ContactName,
    string ContactPhone,
    IReadOnlyList<string> SeatNumbers,
    decimal TotalAmount,
    decimal RefundAmount,
    string Currency,
    DateTime CreatedAt);

/// <summary>An admin cancellation: by default the customer's refund terms apply; a full refund returns everything paid.</summary>
public sealed record AdminCancelRequest(string Reason, bool FullRefund);

public sealed record BookingSettingsResponse(bool CashEnabled, bool PayHereEnabled, decimal CashLimitPerBooking, DateTime UpdatedAt);

public sealed record BookingAdminSummary(int PendingNow, int ConfirmedToday, int CancelledToday, int ExpiredToday, decimal RevenueToday, int SeatsSoldToday, string Currency);

internal sealed class AdminCancelRequestValidator : AbstractValidator<AdminCancelRequest>
{
    public AdminCancelRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MaximumLength(300);
    }
}
