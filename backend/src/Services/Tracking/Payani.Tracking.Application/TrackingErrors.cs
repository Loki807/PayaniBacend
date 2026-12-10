using Payani.BuildingBlocks.Application.Results;

namespace Payani.Tracking.Application;

public static class TrackingErrors
{
    public static readonly Error TripNotFound = Error.NotFound("tracking.not_found", "This trip is not being tracked.");
    public static readonly Error NotStarted = Error.Conflict("tracking.not_started", "Start the trip before sharing its location.");
    public static readonly Error NotRunning = Error.BusinessRule("tracking.not_running", "This trip is not running any more.");
    public static readonly Error Forbidden = Error.Forbidden("tracking.forbidden", "You can follow a trip you are booked on.");
}
