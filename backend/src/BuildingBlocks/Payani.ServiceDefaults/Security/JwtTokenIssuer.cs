using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Payani.BuildingBlocks.Contracts.Security;

namespace Payani.ServiceDefaults.Security;

public sealed class JwtTokenIssuer(IOptions<JwtOptions> options, TimeProvider timeProvider) : IJwtTokenIssuer
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken CreateAccessToken(TokenSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        var jwt = options.Value;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(jwt.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(PayaniClaimTypes.Subject, subject.UserId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(PayaniClaimTypes.PhoneNumber, subject.PhoneNumber),
            new(PayaniClaimTypes.Language, subject.LanguageCode),
        };
        claims.AddRange(subject.Roles.Distinct(StringComparer.Ordinal).Select(role => new Claim(PayaniClaimTypes.Role, role)));

        if (!string.IsNullOrWhiteSpace(subject.FullName))
        {
            claims.Add(new Claim(PayaniClaimTypes.Name, subject.FullName));
        }

        if (subject.OwnerId is { } ownerId)
        {
            claims.Add(new Claim(PayaniClaimTypes.OwnerId, ownerId.ToString()));
        }

        if (subject.DriverId is { } driverId)
        {
            claims.Add(new Claim(PayaniClaimTypes.DriverId, driverId.ToString()));
        }

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                SecurityAlgorithms.HmacSha256),
        };

        return new AccessToken(_handler.CreateToken(descriptor), expires);
    }

    public string CreateRefreshToken()
    {
        Span<byte> bytes = stackalloc byte[64];
        RandomNumberGenerator.Fill(bytes);
        return Base64UrlEncoder.Encode(bytes.ToArray());
    }
}
