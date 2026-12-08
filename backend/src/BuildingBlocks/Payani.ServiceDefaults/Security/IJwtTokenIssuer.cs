namespace Payani.ServiceDefaults.Security;

/// <summary>What goes into an access token.</summary>
public sealed record TokenSubject(
    Guid UserId,
    string PhoneNumber,
    IReadOnlyCollection<string> Roles,
    string? FullName = null,
    Guid? OwnerId = null,
    Guid? DriverId = null,
    string LanguageCode = "en");

/// <summary>A signed access token and when it expires (UTC).</summary>
public sealed record AccessToken(string Token, DateTime ExpiresAtUtc);

/// <summary>Creates signed JWT access tokens. Identity Service issues them; tests use it to call protected APIs.</summary>
public interface IJwtTokenIssuer
{
    AccessToken CreateAccessToken(TokenSubject subject);

    /// <summary>A cryptographically random opaque refresh token (stored hashed by Identity Service).</summary>
    string CreateRefreshToken();
}
