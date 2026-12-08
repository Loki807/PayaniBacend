using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Profile;

public sealed record ProfileResponse(
    Guid Id,
    string PhoneNumber,
    string? FullName,
    string? Email,
    string LanguageCode,
    IReadOnlyList<string> Roles,
    Guid? OwnerId,
    Guid? DriverId,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public sealed record UpdateProfileRequest(string? FullName, string? Email, string LanguageCode);

public sealed record SavedPassengerRequest(string FullName, string PhoneNumber, Gender Gender, string? IdentityNumber, bool IsDefault);

public sealed record SavedPassengerResponse(Guid Id, string FullName, string PhoneNumber, Gender Gender, string? IdentityNumber, bool IsDefault);
