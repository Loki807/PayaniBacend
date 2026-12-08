using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;

namespace Payani.ApiGateway.Tests;

public sealed class GatewayTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Liveness_endpoint_is_healthy()
    {
        var response = await factory.CreateClient().GetAsync("/health/live", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Info_lists_every_service_route()
    {
        using var document = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/gateway/info", Token));

        var clusters = document.RootElement.GetProperty("routes").EnumerateArray()
            .Select(route => route.GetProperty("cluster").GetString())
            .Distinct()
            .ToArray();
        clusters.ShouldBe(
            ["identity", "fleet", "trip", "booking", "payment", "tracking", "notification", "reporting"],
            ignoreOrder: true);
    }

    [Fact]
    public async Task Me_requires_a_token()
    {
        var response = await factory.CreateClient().GetAsync("/gateway/me", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Me_returns_claims_for_a_valid_token()
    {
        var ownerId = Guid.NewGuid();
        var client = ClientWithToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.Owner], OwnerId: ownerId, LanguageCode: "ta"));

        var me = await client.GetFromJsonAsync<JsonElement>("/gateway/me", Token);

        me.GetProperty("ownerId").GetString().ShouldBe(ownerId.ToString());
        me.GetProperty("language").GetString().ShouldBe("ta");
        me.GetProperty("roles").EnumerateArray().Select(role => role.GetString()).ShouldBe([PayaniRoles.Owner]);
    }

    [Fact]
    public async Task Token_signed_with_wrong_key_is_rejected()
    {
        var foreignIssuer = new JwtTokenIssuer(
            Microsoft.Extensions.Options.Options.Create(new JwtOptions { SigningKey = "some-other-signing-key-0123456789-abcdefghijklmnop" }),
            TimeProvider.System);
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", foreignIssuer.CreateAccessToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.SuperAdmin])).Token);

        var response = await client.GetAsync("/gateway/me", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Public_trip_search_is_proxied_without_a_token()
    {
        var echo = await factory.CreateClient().GetFromJsonAsync<EchoResponse>("/api/trip/search?from=Jaffna&to=Colombo", Token);

        echo.ShouldNotBeNull();
        echo.Path.ShouldBe("/api/trip/search");
        echo.CorrelationId.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Correlation_id_is_kept_and_returned()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/trip/routes");
        request.Headers.Add("X-Correlation-Id", "test-123");

        var response = await factory.CreateClient().SendAsync(request, Token);
        var echo = await response.Content.ReadFromJsonAsync<EchoResponse>(Token);

        response.Headers.GetValues("X-Correlation-Id").Single().ShouldBe("test-123");
        echo!.CorrelationId.ShouldBe("test-123");
    }

    [Fact]
    public async Task Protected_service_rejects_anonymous_callers_at_the_gateway()
    {
        var response = await factory.CreateClient().GetAsync("/api/fleet/vehicles", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Signed_in_user_reaches_protected_service_with_token_forwarded()
    {
        var client = ClientWithToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.Owner], OwnerId: Guid.NewGuid()));

        var echo = await client.GetFromJsonAsync<EchoResponse>("/api/fleet/vehicles", Token);

        echo!.Path.ShouldBe("/api/fleet/vehicles");
        echo.Authorization.ShouldStartWith("Bearer ");
    }

    [Fact]
    public async Task Admin_routes_reject_customers()
    {
        var client = ClientWithToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.Customer]));

        var response = await client.GetAsync("/api/trip/admin/routes", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(PayaniRoles.SuperAdmin)]
    [InlineData(PayaniRoles.Operations)]
    [InlineData(PayaniRoles.Finance)]
    [InlineData(PayaniRoles.Support)]
    public async Task Admin_routes_accept_every_admin_role(string role)
    {
        var client = ClientWithToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [role]));

        var response = await client.GetAsync("/api/trip/admin/routes", Token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Unreachable_service_returns_a_gateway_error_not_a_crash()
    {
        var client = ClientWithToken(new TokenSubject(Guid.NewGuid(), "+94771234567", [PayaniRoles.Customer]));

        var response = await client.GetAsync("/api/booking/my", Token);

        ((int)response.StatusCode).ShouldBeOneOf(502, 503);
    }

    [Fact]
    public async Task Cors_preflight_allows_the_configured_web_origin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/trip/search");
        request.Headers.Add("Origin", GatewayFactory.AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await factory.CreateClient().SendAsync(request, Token);

        response.Headers.GetValues("Access-Control-Allow-Origin").Single().ShouldBe(GatewayFactory.AllowedOrigin);
    }

    [Fact]
    public async Task Cors_preflight_ignores_unknown_origins()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/api/trip/search");
        request.Headers.Add("Origin", "https://evil.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        var response = await factory.CreateClient().SendAsync(request, Token);

        response.Headers.Contains("Access-Control-Allow-Origin").ShouldBeFalse();
    }

    private HttpClient ClientWithToken(TokenSubject subject)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", factory.TokenIssuer.CreateAccessToken(subject).Token);
        return client;
    }
}
