using FluentValidation;
using Payani.Booking.Domain;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Booking.Application.Hire;

/// <summary>
/// A customer's request for a private van or an airport transfer. For an airport transfer the customer can pick one
/// of the fixed prices (<paramref name="TransferRateId"/>), which becomes a quote they can accept at once.
/// </summary>
public sealed record CreateHireRequest(
    TripType TripType,
    TransferDirection Direction,
    Guid? AirportStopId,
    Guid? TransferRateId,
    string PickupAddress,
    decimal? PickupLatitude,
    decimal? PickupLongitude,
    string DropAddress,
    string? FlightNumber,
    DateTime PickupAtUtc,
    int PassengerCount,
    int LuggageCount,
    VehicleType VehicleType,
    bool NeedsAirConditioning,
    string ContactName,
    string ContactPhone,
    string? Notes);

public sealed record HireQuoteResponse(
    Guid Id,
    Guid OwnerId,
    string OperatorName,
    Guid? VehicleId,
    string? VehicleDescription,
    decimal Price,
    string Currency,
    string? Message,
    DateTime ValidUntil,
    bool IsFixedPrice,
    QuoteStatus Status);

/// <summary>A hire request as the customer sees it, with every quote.</summary>
public sealed record HireRequestResponse(
    Guid Id,
    TripType TripType,
    TransferDirection Direction,
    Guid? AirportStopId,
    string PickupAddress,
    string DropAddress,
    string? FlightNumber,
    DateTime PickupAtUtc,
    int PassengerCount,
    int LuggageCount,
    VehicleType VehicleType,
    bool NeedsAirConditioning,
    string ContactName,
    string ContactPhone,
    string? Notes,
    HireRequestStatus Status,
    DateTime ExpiresAt,
    Guid? BookingId,
    DateTime CreatedAt,
    IReadOnlyList<HireQuoteResponse> Quotes);

/// <summary>How the customer pays for the accepted quote.</summary>
public sealed record AcceptQuoteRequest(PaymentMethod PaymentMethod);

/// <summary>An open request in the owner's list. The customer's name and phone are shared only after they accept.</summary>
public sealed record OpenHireRequest(
    Guid Id,
    TripType TripType,
    TransferDirection Direction,
    Guid? AirportStopId,
    string PickupAddress,
    string DropAddress,
    string? FlightNumber,
    DateTime PickupAtUtc,
    int PassengerCount,
    int LuggageCount,
    VehicleType VehicleType,
    bool NeedsAirConditioning,
    string? Notes,
    DateTime ExpiresAt,
    int QuoteCount,
    HireQuoteResponse? MyQuote);

/// <summary>An owner's price for a request.</summary>
public sealed record SendQuoteRequest(Guid VehicleId, decimal Price, string? Message, int ValidHours);

/// <summary>An accepted hire in the driver app, with the customer's contact details.</summary>
public sealed record HireJob(
    Guid BookingId,
    Guid TripId,
    string BookingReference,
    TripType TripType,
    TransferDirection Direction,
    string PickupAddress,
    string DropAddress,
    string? FlightNumber,
    DateTime PickupAtUtc,
    int PassengerCount,
    int LuggageCount,
    string? VehicleDescription,
    string ContactName,
    string ContactPhone,
    string? Notes,
    BookingStatus BookingStatus,
    InventoryStatus JobStatus,
    PaymentMethod PaymentMethod,
    PaymentState PaymentState,
    decimal Price,
    decimal CashDue,
    string Currency);

internal sealed class CreateHireRequestValidator : AbstractValidator<CreateHireRequest>
{
    public CreateHireRequestValidator()
    {
        RuleFor(request => request.TripType).Must(type => type is TripType.PrivateHire or TripType.AirportTransfer)
            .WithErrorCode("hire.type").WithMessage("Choose private hire or airport transfer.");
        RuleFor(request => request.Direction).IsInEnum();
        RuleFor(request => request.AirportStopId).NotEmpty().When(request => request.TripType == TripType.AirportTransfer);
        RuleFor(request => request.Direction).NotEqual(TransferDirection.None).When(request => request.TripType == TripType.AirportTransfer);
        RuleFor(request => request.TransferRateId).Null().When(request => request.TripType != TripType.AirportTransfer);
        RuleFor(request => request.PickupAddress).NotEmpty().MinimumLength(3).MaximumLength(300);
        RuleFor(request => request.DropAddress).NotEmpty().MinimumLength(3).MaximumLength(300);
        RuleFor(request => request.PickupLatitude).InclusiveBetween(-90m, 90m).When(request => request.PickupLatitude is not null);
        RuleFor(request => request.PickupLongitude).InclusiveBetween(-180m, 180m).When(request => request.PickupLongitude is not null);
        RuleFor(request => request.FlightNumber).MaximumLength(10).Matches("^[A-Za-z0-9 ]+$").When(request => !string.IsNullOrEmpty(request.FlightNumber));
        RuleFor(request => request.PassengerCount).InclusiveBetween(1, 60);
        RuleFor(request => request.LuggageCount).InclusiveBetween(0, 60);
        RuleFor(request => request.VehicleType).IsInEnum();
        RuleFor(request => request.ContactName).NotEmpty().MaximumLength(100);
        RuleFor(request => request.ContactPhone).NotEmpty().E164Phone();
        RuleFor(request => request.Notes).MaximumLength(500);
    }
}

internal sealed class SendQuoteRequestValidator : AbstractValidator<SendQuoteRequest>
{
    public SendQuoteRequestValidator()
    {
        RuleFor(request => request.VehicleId).NotEmpty();
        RuleFor(request => request.Price).GreaterThan(0m).LessThanOrEqualTo(10_000_000m);
        RuleFor(request => request.Message).MaximumLength(500);
        RuleFor(request => request.ValidHours).InclusiveBetween(1, 72);
    }
}

internal sealed class AcceptQuoteRequestValidator : AbstractValidator<AcceptQuoteRequest>
{
    public AcceptQuoteRequestValidator()
    {
        RuleFor(request => request.PaymentMethod).IsInEnum();
    }
}
