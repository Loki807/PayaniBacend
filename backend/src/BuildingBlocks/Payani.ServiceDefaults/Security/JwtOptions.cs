using System.ComponentModel.DataAnnotations;

namespace Payani.ServiceDefaults.Security;

/// <summary>
/// Bound from the "Jwt" section. The signing key is a secret: set it with user-secrets or the Jwt__SigningKey
/// environment variable (the Aspire AppHost generates one for local runs). Never commit it.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    /// <summary>Minimum key length for HMAC-SHA256, in bytes.</summary>
    public const int MinimumKeyBytes = 32;

    [Required]
    public string Issuer { get; set; } = "payani-identity";

    [Required]
    public string Audience { get; set; } = "payani-api";

    /// <summary>HMAC-SHA256 key, at least 32 bytes (UTF-8).</summary>
    [Required]
    [MinLength(MinimumKeyBytes)]
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>Access token lifetime. Spec: about 15 minutes.</summary>
    [Range(1, 120)]
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Refresh token lifetime (refresh tokens rotate on every use).</summary>
    [Range(1, 365)]
    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>Allowed clock difference between servers.</summary>
    [Range(0, 300)]
    public int ClockSkewSeconds { get; set; } = 30;
}
