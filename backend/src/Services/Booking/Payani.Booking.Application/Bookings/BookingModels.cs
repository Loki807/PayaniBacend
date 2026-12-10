using FluentValidation;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.Application.Bookings;

/// <summary>
/// Step two of booking: turn a seat hold into a booking. Passengers are listed in seat order (or name a held seat
/// each). The contact is the payer, who may be abroad and book for family; each passenger has their own phone.
/// </summary>
public sealed record CreateBookingRequest(
    Guid HoldId,
    IReadOnlyList<PassengerRequest> Passengers,
    ContactRequest Contact,
    PaymentMethod PaymentMethod,
    Guid? PickupPointId,
    Guid? DropPointId,
    string? PromoCode);

public sealed record PassengerRequest(string FullName, string PhoneNumber, PassengerGender Gender, string? SeatNumber, string? IdentityNumber);

public sealed record ContactRequest(string Name, string Phone, string? Email, bool IsForSomeoneElse);

public sealed record CancelBookingRequest(string Reason);

public sealed record BookingResponse(
    Guid Id,
    string Reference,
    Guid TripId,
    TripType TripType,
    BookingStatus Status,
    PaymentMethod PaymentMethod,
    PaymentState PaymentState,
    string? RouteName,
    string? OperatorName,
    string? FromStopName,
    string? ToStopName,
    string? PickupPointName,
    string? DropPointName,
    DateTime DepartureUtc,
    DateTimeOffset DepartureLocal,
    DateTime? ArrivalUtc,
    decimal SeatSubtotal,
    decimal BookingFee,
    decimal DiscountAmount,
    decimal TotalAmount,
    string Currency,
    string? PromoCode,
    DateTime? HoldExpiresAtUtc,
    string ContactName,
    string ContactPhone,
    string? ContactEmail,
    bool IsForSomeoneElse,
    DateTime CreatedAt,
    DateTime? ConfirmedAt,
    DateTime? CancelledAt,
    string? CancellationReason,
    decimal RefundAmount,
    IReadOnlyList<RefundRuleResponse> RefundRules,
    IReadOnlyList<PassengerResponse> Passengers,
    ReviewResponse? Review,
    bool CanReview);

public sealed record PassengerResponse(Guid Id, string FullName, string PhoneNumber, PassengerGender Gender, string? SeatNumber, PassengerStatus Status, TicketResponse? Ticket);

/// <summary>The QR e-ticket: draw <see cref="QrPayload"/> as a QR code.</summary>
public sealed record TicketResponse(string Code, string QrPayload, bool IsVoid, DateTime? ScannedAt);

public sealed record RefundRuleResponse(int MinHoursBeforeDeparture, decimal RefundPercent);

/// <summary>A short line in "My bookings".</summary>
public sealed record BookingListItem(
    Guid Id,
    string Reference,
    BookingStatus Status,
    PaymentState PaymentState,
    TripType TripType,
    string? FromStopName,
    string? ToStopName,
    DateTime DepartureUtc,
    DateTimeOffset DepartureLocal,
    int Seats,
    decimal TotalAmount,
    string Currency,
    DateTime CreatedAt);

/// <summary>What cancelling now would refund, before the customer confirms.</summary>
public sealed record CancellationQuote(Guid BookingId, bool CanCancel, decimal RefundAmount, decimal PaidAmount, string Currency, string? Reason);

internal sealed class CreateBookingRequestValidator : AbstractValidator<CreateBookingRequest>
{
    public CreateBookingRequestValidator()
    {
        RuleFor(request => request.HoldId).NotEmpty();
        RuleFor(request => request.PaymentMethod).IsInEnum();
        RuleFor(request => request.Passengers).NotEmpty();
        RuleForEach(request => request.Passengers).ChildRules(passenger =>
        {
            passenger.RuleFor(item => item.FullName).NotEmpty().MaximumLength(100);
            passenger.RuleFor(item => item.PhoneNumber).NotEmpty().E164Phone();
            passenger.RuleFor(item => item.Gender).IsInEnum();
            passenger.RuleFor(item => item.SeatNumber).MaximumLength(10);
            passenger.RuleFor(item => item.IdentityNumber).MaximumLength(20);
        });
        RuleFor(request => request.Contact).NotNull();
        RuleFor(request => request.Contact.Name).NotEmpty().MaximumLength(100).When(request => request.Contact is not null);
        RuleFor(request => request.Contact.Phone).NotEmpty().E164Phone().When(request => request.Contact is not null);
        RuleFor(request => request.Contact.Email).EmailAddress().MaximumLength(200).When(request => !string.IsNullOrEmpty(request.Contact?.Email));
        RuleFor(request => request.PromoCode).MaximumLength(30);
    }
}

internal sealed class CancelBookingRequestValidator : AbstractValidator<CancelBookingRequest>
{
    public CancelBookingRequestValidator()
    {
        RuleFor(request => request.Reason).NotEmpty().MinimumLength(3).MaximumLength(300);
    }
}
