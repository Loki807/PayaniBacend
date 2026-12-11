using Payani.BuildingBlocks.Application.Results;

namespace Payani.Booking.Application.Common;

public static class BookingErrors
{
    public static readonly Error TripNotFound = Error.NotFound("trip.not_found", "Trip was not found.");
    public static readonly Error TripNotBookable = Error.BusinessRule("trip.not_bookable", "This trip is no longer open for booking.");
    public static readonly Error TripUnavailable = Error.Failure("trip.unavailable", "Trip details could not be loaded. Please try again.");
    public static readonly Error SeatsUnknown = Error.BusinessRule("hold.unknown_seat", "One or more seats do not exist on this vehicle.");
    public static readonly Error SeatsTaken = Error.Conflict("hold.seats_taken", "One or more of these seats were just taken. Please pick again.");
    public static readonly Error NotEnoughSeats = Error.Conflict("hold.not_enough_seats", "Not enough seats are left on this trip.");
    public static readonly Error TooManySeats = Error.BusinessRule("hold.too_many", "You can book at most 10 seats at a time.");
    public static readonly Error HoldNotFound = Error.NotFound("hold.not_found", "Your seat hold has run out. Please pick your seats again.");
    public static readonly Error PassengerCountMismatch = Error.BusinessRule("booking.passenger_count", "Add one passenger for each held seat.");
    public static readonly Error SeatNotInHold = Error.BusinessRule("booking.seat_not_held", "A passenger's seat is not one of your held seats.");
    public static readonly Error LadiesOnlySeat = Error.BusinessRule("booking.ladies_only", "A ladies-only seat needs a female passenger.");
    public static readonly Error PickupPointUnknown = Error.BusinessRule("booking.pickup_point", "Pick one of the pickup points of your boarding stop.");
    public static readonly Error DropPointUnknown = Error.BusinessRule("booking.drop_point", "Pick one of the drop points of your leaving stop.");
    public static readonly Error PaymentMethodOff = Error.BusinessRule("booking.payment_method", "This payment method is not available right now.");
    public static readonly Error CashLimit = Error.BusinessRule("booking.cash_limit", "This booking is above the cash limit. Please pay by card or bank.");
    public static readonly Error PromoInvalid = Error.BusinessRule("promo.invalid", "This promo code is not valid for this booking.");
    public static readonly Error PromoNotFound = Error.NotFound("promo.not_found", "Promo code was not found.");
    public static readonly Error PromoCodeTaken = Error.Conflict("promo.code_taken", "A promo code with this code already exists.");
    public static readonly Error PromoUsed = Error.BusinessRule("promo.used", "You have already used this promo code.");
    public static readonly Error BookingNotFound = Error.NotFound("booking.not_found", "Booking was not found.");
    public static readonly Error NotCancellable = Error.BusinessRule("booking.not_cancellable", "This booking can no longer be cancelled.");
    public static readonly Error Departed = Error.BusinessRule("booking.departed", "The trip has already left; this booking can no longer be cancelled.");
    public static readonly Error NotCashDue = Error.BusinessRule("booking.not_cash_due", "This booking has no cash waiting to be collected.");
    public static readonly Error AlreadyReviewed = Error.Conflict("review.exists", "You have already rated this trip.");
    public static readonly Error NotReviewable = Error.BusinessRule("review.not_yet", "You can rate a trip after you have travelled.");
    public static readonly Error TicketNotFound = Error.NotFound("ticket.not_found", "This QR code is not a Payani ticket.");
    public static readonly Error TicketWrongTrip = Error.BusinessRule("ticket.wrong_trip", "This ticket is for a different trip.");
    public static readonly Error TicketNotValid = Error.BusinessRule("ticket.not_valid", "This booking is cancelled or not paid yet.");
    public static readonly Error TicketVoid = Error.BusinessRule("ticket.void", "This ticket was cancelled.");
    public static readonly Error TicketAlreadyScanned = Error.Conflict("ticket.already_scanned", "This ticket was already scanned.");
    public static readonly Error PassengerNotFound = Error.NotFound("passenger.not_found", "Passenger was not found.");
    public static readonly Error PassengerNotBoardable = Error.BusinessRule("passenger.not_booked", "This passenger's seat was cancelled.");
    public static readonly Error PassengerBoarded = Error.BusinessRule("passenger.boarded", "This passenger has already boarded.");
    public static readonly Error HireNotFound = Error.NotFound("hire.not_found", "Hire request was not found.");
    public static readonly Error QuoteNotFound = Error.NotFound("hire.quote_not_found", "Quote was not found.");
    public static readonly Error TransferRateUnavailable = Error.BusinessRule("hire.rate_unavailable", "This fixed price is no longer offered. Please pick another.");
    public static readonly Error HireVehicleUnknown = Error.BusinessRule("hire.vehicle", "Pick one of your approved vehicles.");
    public static readonly Error HireVehicleTooSmall = Error.BusinessRule("hire.vehicle_small", "This vehicle has fewer seats than the passengers.");
    public static readonly Error OwnerNotApproved = Error.Forbidden("operator.not_approved", "Your owner account is not approved yet, or it is suspended.");
    public static readonly Error HireJobNotFound = Error.NotFound("hire.job_not_found", "Hire job was not found.");
    public static readonly Error HireJobTooEarly = Error.BusinessRule("hire.too_early", "A hire can be started from 2 hours before pickup.");
    public static readonly Error HireJobCannotStart = Error.BusinessRule("hire.cannot_start", "Only a confirmed hire that has not started can be started.");
    public static readonly Error HireJobNotRunning = Error.BusinessRule("hire.not_running", "Only a running hire can be ended.");
    public static readonly Error Busy = Error.Conflict("booking.busy", "Many people are booking this trip right now. Please try again.");
}
