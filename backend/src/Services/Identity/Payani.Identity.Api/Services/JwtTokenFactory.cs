using Microsoft.Extensions.Options;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Domain.Users;
using Payani.ServiceDefaults.Security;

namespace Payani.Identity.Api.Services;

/// <summary>Turns a <see cref="User"/> into signed tokens with the shared JWT issuer.</summary>
public sealed class JwtTokenFactory(IJwtTokenIssuer issuer, IOptions<JwtOptions> options) : ITokenFactory
{
    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(options.Value.RefreshTokenDays);

    public (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var token = issuer.CreateAccessToken(new TokenSubject(
            user.Id,
            user.PhoneNumber,
            user.RoleNames,
            user.FullName,
            user.OwnerId,
            user.DriverId,
            user.LanguageCode));
        return (token.Token, token.ExpiresAtUtc);
    }

    public string CreateRefreshToken() => issuer.CreateRefreshToken();
}
