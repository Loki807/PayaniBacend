using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Auth;
using Testcontainers.MsSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Payani.Identity.IntegrationTests.IdentityApiFactory))]

namespace Payani.Identity.IntegrationTests;

/// <summary>
/// The real Identity API on real SQL Server and Redis containers (needs Docker). RabbitMQ is replaced by the
/// in-memory transport, and SMS by <see cref="CapturingOtpSender"/> so tests can read the codes.
/// </summary>
public sealed class IdentityApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    public CapturingOtpSender Sms { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _redis.StartAsync());
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
        await _redis.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "IdentityDb",
        };

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:identitydb", sql.ConnectionString);
        builder.UseSetting("ConnectionStrings:redis", _redis.GetConnectionString());
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Otp:EnableTestNumbers", "true");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IOtpSender>();
            services.AddSingleton<IOtpSender>(Sms);
        });
    }

    /// <summary>Signs in through the OTP endpoints and returns the tokens.</summary>
    public async Task<AuthResponse> SignInAsync(string phoneNumber, string? code = null, string? fullName = null)
    {
        var ct = TestContext.Current.CancellationToken;
        using var client = CreateClient();
        var challenge = await RequestOtpAsync(client, phoneNumber);
        var verify = await client.PostAsJsonAsync("/api/identity/auth/otp/verify",
            new VerifyOtpRequest(challenge.ChallengeId, code ?? Sms.LastCodeFor(challenge.PhoneNumber), fullName, null, "xunit"), ct);
        verify.EnsureSuccessStatusCode();
        return (await verify.Content.ReadFromJsonAsync<AuthResponse>(ct))!;
    }

    public static async Task<RequestOtpResponse> RequestOtpAsync(HttpClient client, string phoneNumber, string? languageCode = null)
    {
        var ct = TestContext.Current.CancellationToken;
        var response = await client.PostAsJsonAsync("/api/identity/auth/otp/request", new RequestOtpRequest(phoneNumber, languageCode), ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RequestOtpResponse>(ct))!;
    }

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }
}

public sealed class CapturingOtpSender : IOtpSender
{
    private readonly ConcurrentDictionary<string, (string Code, string Language)> _last = new();

    public Task SendAsync(string phoneNumber, string code, string languageCode, TimeSpan validFor, CancellationToken cancellationToken)
    {
        _last[phoneNumber] = (code, languageCode);
        return Task.CompletedTask;
    }

    public string LastCodeFor(string phoneNumber) =>
        _last.TryGetValue(phoneNumber, out var sent) ? sent.Code : throw new InvalidOperationException($"No code was sent to {phoneNumber}.");

    public string LastLanguageFor(string phoneNumber) => _last[phoneNumber].Language;

    public bool WasSentTo(string phoneNumber) => _last.ContainsKey(phoneNumber);
}
