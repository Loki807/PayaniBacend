namespace Payani.Identity.Application.Auth;

public sealed record RequestOtpRequest(string PhoneNumber, string? LanguageCode);

public sealed record RequestOtpResponse(Guid ChallengeId, string PhoneNumber, DateTime ExpiresAt, int ResendAfterSeconds, int CodeLength);

public sealed record VerifyOtpRequest(Guid ChallengeId, string Code, string? FullName, string? LanguageCode, string? DeviceName);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken, bool AllDevices = false);

public sealed record AuthUser(
    Guid Id,
    string PhoneNumber,
    string? FullName,
    string? Email,
    string LanguageCode,
    IReadOnlyList<string> Roles,
    Guid? OwnerId,
    Guid? DriverId);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    bool IsNewUser,
    AuthUser User);
