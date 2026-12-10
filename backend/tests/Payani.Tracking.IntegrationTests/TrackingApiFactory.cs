using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;
using Payani.Tracking.Application;
using Payani.Tracking.Infrastructure.Persistence;
using Testcontainers.MsSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Payani.Tracking.IntegrationTests.TrackingApiFactory))]

namespace Payani.Tracking.IntegrationTests;

/// <summary>
/// The real Tracking API, SignalR hub included, on real SQL Server and Redis containers (needs Docker). RabbitMQ is
/// the in-memory transport and Booking Service's "is this customer booked" check is <see cref="FakeBookingAccess"/>.
/// </summary>
public sealed class TrackingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    public FakeBookingAccess Bookings { get; } = new();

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
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "TrackingDb" };
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:trackingdb", sql.ConnectionString);
        builder.UseSetting("ConnectionStrings:redis", _redis.GetConnectionString());
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
        builder.ConfigureTestServices(services => services.AddSingleton<IBookingAccess>(Bookings));
    }

    public string TokenFor(TokenSubject subject) => Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(subject).Token;

    public HttpClient ClientFor(TokenSubject subject)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenFor(subject));
        return client;
    }

    public static TokenSubject Customer(Guid? userId = null) => new(userId ?? Guid.NewGuid(), RandomPhone(), [PayaniRoles.Customer]);

    public static TokenSubject Driver(Guid ownerId, Guid? driverId = null) => new(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Driver], "Demo Driver", ownerId, driverId ?? Guid.NewGuid());

    public static TokenSubject Admin() => new(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Operations]);

    /// <summary>A SignalR connection to /hubs/tracking through the test server, signed in as <paramref name="subject"/>.</summary>
    public async Task<HubConnection> ConnectAsync(TokenSubject subject)
    {
        var token = TokenFor(subject);
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Server.BaseAddress, "hubs/tracking"), options =>
            {
                options.HttpMessageHandlerFactory = _ => Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                options.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        await connection.StartAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    public async Task WaitUntilAsync(Func<TrackingDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<TrackingDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not consumed in time.");
    }

    public static string RandomPhone() => "+9477" + RandomNumberGenerator.GetInt32(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Booking Service's answer, from memory: which customers are booked on which trips.</summary>
public sealed class FakeBookingAccess : IBookingAccess
{
    private readonly ConcurrentDictionary<(Guid UserId, Guid TripId), bool> _travelling = new();

    public void Book(Guid userId, Guid tripId) => _travelling[(userId, tripId)] = true;

    public Task<bool> IsTravellingAsync(Guid tripId, string accessToken, CancellationToken cancellationToken)
    {
        var subject = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(accessToken).Subject;
        return Task.FromResult(Guid.TryParse(subject, out var userId) && _travelling.ContainsKey((userId, tripId)));
    }
}
