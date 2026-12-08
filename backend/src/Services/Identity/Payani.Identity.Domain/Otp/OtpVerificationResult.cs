namespace Payani.Identity.Domain.Otp;

public enum OtpVerificationResult
{
    Success = 0,
    Invalid = 1,
    Expired = 2,
    TooManyAttempts = 3,
    AlreadyUsed = 4,
}
