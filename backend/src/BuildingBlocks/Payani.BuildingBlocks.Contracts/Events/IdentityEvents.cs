namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>A user completed their first OTP login. Published by Identity Service.</summary>
public sealed record UserRegistered(
    Guid UserId,
    string PhoneNumber,
    string? FullName,
    string Role,
    string LanguageCode) : IntegrationEvent;

/// <summary>
/// A login code was issued for a phone number. Published by Identity Service through its outbox; Notification
/// Service sends the SMS. Consumers must never log or store <see cref="Code"/> in clear text.
/// </summary>
public sealed record OtpRequested(
    string PhoneNumber,
    string Code,
    string LanguageCode,
    int ExpiresInMinutes) : IntegrationEvent;
