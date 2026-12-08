using Payani.BuildingBlocks.Application.Results;

namespace Payani.Identity.Application.Common;

public static class IdentityErrors
{
    public static readonly Error ChallengeNotFound = Error.NotFound("otp.not_found", "This code request was not found. Ask for a new code.");
    public static readonly Error OtpInvalid = Error.Validation(new Dictionary<string, string[]> { ["code"] = ["The code is not correct."] }) with { Code = "otp.invalid", Message = "The code is not correct." };
    public static readonly Error OtpExpired = Error.BusinessRule("otp.expired", "The code has expired. Ask for a new code.");
    public static readonly Error OtpTooManyAttempts = Error.BusinessRule("otp.too_many_attempts", "Too many wrong codes. Ask for a new code.");
    public static readonly Error OtpAlreadyUsed = Error.BusinessRule("otp.already_used", "This code was already used. Ask for a new code.");
    public static readonly Error UserBlocked = Error.Forbidden("user.blocked", "This account is blocked. Please contact Payani support.");
    public static readonly Error RefreshTokenInvalid = Error.Unauthorized("token.invalid", "Your session has ended. Please sign in again.");
    public static readonly Error UserNotFound = Error.NotFound("user.not_found", "User was not found.");
    public static readonly Error PassengerNotFound = Error.NotFound("passenger.not_found", "Saved passenger was not found.");

    public static Error OtpThrottled(TimeSpan retryAfter, string reason) =>
        new("otp.throttled", reason, ErrorType.BusinessRule, new Dictionary<string, string[]>
        {
            ["retryAfterSeconds"] = [((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture)],
        });
}
