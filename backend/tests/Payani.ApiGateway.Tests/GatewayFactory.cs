using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.ServiceDefaults.Security;

namespace Payani.ApiGateway.Tests;

/// <summary>
/// Runs the real gateway in memory. A small fake "trip-api" backend on a random local port answers proxied
/// requests and echoes what it received, so routing, headers and auth can be checked end to end.
/// </summary>
public sealed class GatewayFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "gateway-tests-signing-key-0123456789-abcdefghijklmnop";
    public const string AllowedOrigin = "http://localhost:4200";

    private WebApplication? _fakeBackend;

    public string BackendAddress { get; private set; } = string.Empty;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _fakeBackend = builder.Build();
        _fakeBackend.MapGet("/health/ready", () => Results.Ok());
        _fakeBackend.Map("/api/{**rest}", (HttpContext context) => Results.Ok(new EchoResponse(
            context.Request.Path,
            context.Request.Headers["X-Correlation-Id"].ToString(),
            context.Request.Headers.Authorization.ToString())));
        await _fakeBackend.StartAsync();
        BackendAddress = _fakeBackend.Services.GetRequiredService<IServer>()
            .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
    }

    public IJwtTokenIssuer TokenIssuer => Services.GetRequiredService<IJwtTokenIssuer>();

    public JwtOptions JwtOptions => Services.GetRequiredService<IOptions<JwtOptions>>().Value;

    public new async ValueTask DisposeAsync()
    {
        if (_fakeBackend is not null)
        {
            await _fakeBackend.DisposeAsync();
        }

        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Cors:AllowedOrigins:0", AllowedOrigin);
        builder.UseSetting("RateLimiting:OtpPermitLimit", "3");
        builder.UseSetting("RateLimiting:OtpWindowSeconds", "300");

        // Every service resolves to the fake backend, except booking, which points at a closed port.
        foreach (var service in new[] { "identity", "fleet", "trip", "payment", "tracking", "notification", "reporting" })
        {
            builder.UseSetting($"Services:{service}-api:http:0", BackendAddress);
        }

        builder.UseSetting("Services:booking-api:http:0", "http://127.0.0.1:9");
    }
}

public sealed record EchoResponse(string Path, string CorrelationId, string Authorization);
