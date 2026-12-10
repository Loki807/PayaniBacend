using Payani.BuildingBlocks.Application.Results;

namespace Payani.Trip.Application.Common;

public static class TripErrors
{
    public static readonly Error StopNotFound = Error.NotFound("stop.not_found", "Stop was not found.");
    public static readonly Error PickupPointNotFound = Error.NotFound("pickup_point.not_found", "Pickup point was not found.");
    public static readonly Error StopCodeTaken = Error.Conflict("stop.code_taken", "Another stop already uses this code.");
    public static readonly Error RouteNotFound = Error.NotFound("route.not_found", "Route was not found.");
    public static readonly Error RouteCodeTaken = Error.Conflict("route.code_taken", "Another route already uses this code or slug.");
    public static readonly Error LayoutNotFound = Error.NotFound("layout.not_found", "Seat layout was not found.");
    public static readonly Error LayoutNameTaken = Error.Conflict("layout.name_taken", "A seat layout with this name already exists.");
    public static readonly Error ScheduleNotFound = Error.NotFound("schedule.not_found", "Schedule was not found.");
    public static readonly Error TripNotFound = Error.NotFound("trip.not_found", "Trip was not found.");
    public static readonly Error TripCannotStart = Error.BusinessRule("trip.cannot_start", "Only a scheduled trip can be started.");
    public static readonly Error TripTooEarly = Error.BusinessRule("trip.too_early", "A trip can be started from 2 hours before departure.");
    public static readonly Error TripTooLate = Error.BusinessRule("trip.too_late", "This trip's time has passed; ask Payani support to close it.");
    public static readonly Error TripNotRunning = Error.BusinessRule("trip.not_running", "Only a running trip can be ended.");
    public static readonly Error PricingRuleNotFound = Error.NotFound("pricing.not_found", "Pricing rule was not found.");
    public static readonly Error BookingFeeExists = Error.Conflict("booking_fee.exists", "A booking fee for this trip type already starts on that date.");
    public static readonly Error PolicyNotFound = Error.NotFound("policy.not_found", "Cancellation policy was not found.");
    public static readonly Error TransferRateNotFound = Error.NotFound("transfer.not_found", "Transfer rate was not found.");
    public static readonly Error NotAnOperator = Error.Forbidden("operator.not_approved", "Your owner account is not approved yet, or it is suspended.");
    public static readonly Error VehicleNotApproved = Error.BusinessRule("vehicle.not_approved", "Pick one of your approved vehicles.");
    public static readonly Error DriverNotFound = Error.BusinessRule("driver.not_found", "Pick one of your approved drivers.");
    public static readonly Error LayoutDoesNotFitVehicle = Error.BusinessRule("layout.vehicle_mismatch", "This seat layout is for a different vehicle type, or has more seats than the vehicle.");
    public static readonly Error RouteInactive = Error.BusinessRule("route.inactive", "This route is not active.");
    public static readonly Error NotAnAirport = Error.BusinessRule("transfer.not_airport", "Transfer rates start at an airport stop.");
    public static readonly Error SameStops = Error.BusinessRule("search.same_stops", "Pick two different stops.");
}
