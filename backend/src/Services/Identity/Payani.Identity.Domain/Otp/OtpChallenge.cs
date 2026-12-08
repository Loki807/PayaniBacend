using System.Security.Cryptography;
using System.Text;
using Payani.BuildingBlocks.Domain;

namespace Payani.Identity.Domain.Otp;

/// <summary>
/// One OTP sent to a phone. Only a salted SHA-256 hash of the code is stored. A challenge can be used once,
/// expires after a few minutes and locks after too many wrong codes.
/// </summary>
public sealed class OtpChallenge : Entity
{
    private OtpChallenge()
    {
        PhoneNumber = string.Empty;
        CodeHash = string.Empty;
        Salt = string.Empty;
    }

    private OtpChallenge(Guid id, string phoneNumber, string codeHash, string salt, DateTime createdAt, DateTime expiresAt, int maxAttempts, string? requestIp)
        : base(id)
    {
        PhoneNumber = phoneNumber;
        CodeHash = codeHash;
        Salt = salt;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        MaxAttempts = maxAttempts;
        RequestIp = requestIp;
    }

    public string PhoneNumber { get; private set; }

    public string CodeHash { get; private set; }

    public string Salt { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime ExpiresAt { get; private set; }

    public int Attempts { get; private set; }

    public int MaxAttempts { get; private set; }

    public DateTime? ConsumedAt { get; private set; }

    public string? RequestIp { get; private set; }

    public static OtpChallenge Create(string phoneNumber, string code, DateTime utcNow, TimeSpan lifetime, int maxAttempts, string? requestIp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phoneNumber);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (lifetime <= TimeSpan.Zero || maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), "Lifetime and max attempts must be positive.");
        }

        var salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        return new OtpChallenge(Guid.NewGuid(), phoneNumber, Hash(code, salt), salt, utcNow, utcNow.Add(lifetime), maxAttempts, requestIp);
    }

    /// <summary>Generates a random numeric code of the given length (cryptographically secure).</summary>
    public static string GenerateCode(int length)
    {
        if (length is < 4 or > 8)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "OTP length must be between 4 and 8.");
        }

        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)('0' + RandomNumberGenerator.GetInt32(0, 10)));
        }

        return builder.ToString();
    }

    public OtpVerificationResult Verify(string code, DateTime utcNow)
    {
        if (ConsumedAt is not null)
        {
            return OtpVerificationResult.AlreadyUsed;
        }

        if (utcNow >= ExpiresAt)
        {
            return OtpVerificationResult.Expired;
        }

        if (Attempts >= MaxAttempts)
        {
            return OtpVerificationResult.TooManyAttempts;
        }

        Attempts++;
        var expected = Convert.FromHexString(CodeHash);
        var actual = Convert.FromHexString(Hash(code?.Trim() ?? string.Empty, Salt));
        if (!CryptographicOperations.FixedTimeEquals(expected, actual))
        {
            return Attempts >= MaxAttempts ? OtpVerificationResult.TooManyAttempts : OtpVerificationResult.Invalid;
        }

        ConsumedAt = utcNow;
        return OtpVerificationResult.Success;
    }

    public int RemainingAttempts => Math.Max(0, MaxAttempts - Attempts);

    private static string Hash(string code, string salt) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{salt}:{code}")));
}
