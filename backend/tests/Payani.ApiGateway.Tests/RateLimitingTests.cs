using System.Net;
using System.Net.Http.Json;

namespace Payani.ApiGateway.Tests;

/// <summary>Uses its own gateway instance so the OTP counter starts at zero.</summary>
public sealed class RateLimitingTests : IAsyncLifetime
{
    private readonly GatewayFactory _factory = new();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task Otp_endpoint_is_limited_per_client()
    {
        var client = _factory.CreateClient();
        var token = TestContext.Current.CancellationToken;

        // The test factory allows 3 OTP requests per window.
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var allowed = await client.PostAsJsonAsync("/api/identity/auth/otp/request", new { phoneNumber = "+94771234567" }, token);
            allowed.StatusCode.ShouldBe(HttpStatusCode.OK, $"attempt {attempt}");
        }

        var limited = await client.PostAsJsonAsync("/api/identity/auth/otp/request", new { phoneNumber = "+94771234567" }, token);

        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.Contains("Retry-After").ShouldBeTrue();
    }

    [Fact]
    public async Task Token_refresh_is_not_counted_against_the_otp_limit()
    {
        var client = _factory.CreateClient();
        var token = TestContext.Current.CancellationToken;

        // Apps refresh tokens often; only sending and checking codes is limited per client.
        for (var attempt = 1; attempt <= 6; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/identity/auth/refresh", new { refreshToken = "x" }, token);
            response.StatusCode.ShouldNotBe(HttpStatusCode.TooManyRequests, $"attempt {attempt}");
        }
    }
}
