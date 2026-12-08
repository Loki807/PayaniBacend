using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;

namespace Payani.BuildingBlocks.Tests.Security;

public sealed class JwtTokenIssuerTests
{
    private static readonly JwtOptions Options = new()
    {
        Issuer = "payani-identity",
        Audience = "payani-api",
        SigningKey = "unit-test-signing-key-that-is-long-enough-0123456789",
        AccessTokenMinutes = 15,
    };

    [Fact]
    public async Task Issued_token_validates_and_carries_payani_claims()
    {
        var issuer = new JwtTokenIssuer(Microsoft.Extensions.Options.Options.Create(Options), TimeProvider.System);
        var userId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();

        var token = issuer.CreateAccessToken(new TokenSubject(
            userId, "+94771234567", [PayaniRoles.Owner], "Kumaran Travels", OwnerId: ownerId, LanguageCode: "ta"));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(
            token.Token, AuthenticationExtensions.CreateValidationParameters(Options));

        result.IsValid.ShouldBeTrue(result.Exception?.Message);
        result.ClaimsIdentity.FindFirst(PayaniClaimTypes.Subject)!.Value.ShouldBe(userId.ToString());
        result.ClaimsIdentity.FindFirst(PayaniClaimTypes.OwnerId)!.Value.ShouldBe(ownerId.ToString());
        result.ClaimsIdentity.FindFirst(PayaniClaimTypes.Language)!.Value.ShouldBe("ta");
        result.ClaimsIdentity.FindAll(PayaniClaimTypes.Role).Select(claim => claim.Value).ShouldBe([PayaniRoles.Owner]);
        (token.ExpiresAtUtc - DateTime.UtcNow).TotalMinutes.ShouldBeInRange(14, 15.1);
    }

    [Fact]
    public async Task Token_signed_with_another_key_is_rejected()
    {
        var otherKey = new JwtOptions { SigningKey = "a-completely-different-signing-key-0123456789abcdef" };
        var token = new JwtTokenIssuer(Microsoft.Extensions.Options.Options.Create(otherKey), TimeProvider.System)
            .CreateAccessToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.Customer]));

        var result = await new JsonWebTokenHandler().ValidateTokenAsync(
            token.Token, AuthenticationExtensions.CreateValidationParameters(Options));

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Refresh_tokens_are_random_and_long()
    {
        var issuer = new JwtTokenIssuer(Microsoft.Extensions.Options.Options.Create(Options), TimeProvider.System);

        var first = issuer.CreateRefreshToken();
        var second = issuer.CreateRefreshToken();

        first.ShouldNotBe(second);
        first.Length.ShouldBeGreaterThanOrEqualTo(80);
    }
}
