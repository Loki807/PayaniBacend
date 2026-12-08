namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>A user completed their first OTP login. Published by Identity Service.</summary>
public sealed record UserRegistered(
    Guid UserId,
    string PhoneNumber,
    string? FullName,
    string Role,
    string LanguageCode) : IntegrationEvent;
