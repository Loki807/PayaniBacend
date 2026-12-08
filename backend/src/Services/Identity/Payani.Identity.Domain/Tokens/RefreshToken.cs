using System.Security.Cryptography;
using System.Text;
using Payani.BuildingBlocks.Domain;

namespace Payani.Identity.Domain.Tokens;

/// <summary>
/// A refresh token. Only its SHA-256 hash is stored. Tokens rotate: each use revokes the token and issues a new one in
/// the same family. If a revoked token is used again, the whole family is revoked (the token was probably stolen).
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    private RefreshToken(Guid id, Guid userId, string tokenHash, Guid familyId, DateTime createdAt, DateTime expiresAt, string? createdByIp, string? deviceName)
        : base(id)
    {
        UserId = userId;
        TokenHash = tokenHash;
        FamilyId = familyId;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        CreatedByIp = createdByIp;
        DeviceName = deviceName;
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; }

    /// <summary>All tokens created from one login share a family id.</summary>
    public Guid FamilyId { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public string? CreatedByIp { get; private set; }

    public string? DeviceName { get; private set; }

    public DateTime? RevokedAt { get; private set; }

    public string? RevokedReason { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public bool IsActive(DateTime utcNow) => !IsRevoked && utcNow < ExpiresAt;

    public static RefreshToken Issue(Guid userId, string rawToken, DateTime utcNow, TimeSpan lifetime, string? ip, string? deviceName, Guid? familyId = null) =>
        new(Guid.NewGuid(), userId, HashToken(rawToken), familyId ?? Guid.NewGuid(), utcNow, utcNow.Add(lifetime), ip, Truncate(deviceName, 100));

    /// <summary>Revokes this token and returns its replacement in the same family.</summary>
    public RefreshToken Rotate(string newRawToken, DateTime utcNow, TimeSpan lifetime, string? ip)
    {
        if (!IsActive(utcNow))
        {
            throw new DomainException("token.inactive", "This refresh token can no longer be used.");
        }

        var replacement = Issue(UserId, newRawToken, utcNow, lifetime, ip, DeviceName, FamilyId);
        Revoke(utcNow, "rotated");
        ReplacedByTokenId = replacement.Id;
        return replacement;
    }

    public void Revoke(DateTime utcNow, string reason)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = utcNow;
        RevokedReason = Truncate(reason, 50);
    }

    public static string HashToken(string rawToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rawToken);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
    }

    private static string? Truncate(string? value, int length) =>
        value is null ? null : value.Length <= length ? value : value[..length];
}
