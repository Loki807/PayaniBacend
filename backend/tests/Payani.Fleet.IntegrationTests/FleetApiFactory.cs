using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Fleet.IntegrationTests.FleetApiFactory))]

namespace Payani.Fleet.IntegrationTests;

/// <summary>
/// The real Fleet API on a real SQL Server container (needs Docker). RabbitMQ is replaced by the in-memory
/// transport; published integration events are collected so tests can check them.
/// </summary>
public sealed class FleetApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly string _documentsRoot = Path.Combine(Path.GetTempPath(), "payani-fleet-tests", Guid.NewGuid().ToString("N"));

    public EventCollector Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        _ = Server;
        var bus = Services.GetRequiredService<IBus>();
        var handle = bus.ConnectReceiveEndpoint("fleet-tests-events", endpoint =>
        {
            endpoint.Handler<OwnerApproved>(context => Events.Add(context.Message));
            endpoint.Handler<OwnerPayeeUpdated>(context => Events.Add(context.Message));
            endpoint.Handler<VehicleApproved>(context => Events.Add(context.Message));
            endpoint.Handler<DriverApproved>(context => Events.Add(context.Message));
            endpoint.Handler<OwnerSuspended>(context => Events.Add(context.Message));
            endpoint.Handler<VehicleSuspended>(context => Events.Add(context.Message));
        });
        await handle.Ready;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
        if (Directory.Exists(_documentsRoot))
        {
            Directory.Delete(_documentsRoot, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "FleetDb",
        };

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:fleetdb", sql.ConnectionString);
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("DocumentStorage:RootPath", _documentsRoot);
    }

    /// <summary>A client signed in as a new user with the given roles (tokens are signed with the test key).</summary>
    public HttpClient ClientFor(Guid userId, params string[] roles) => ClientFor(new TokenSubject(userId, RandomPhone(), roles));

    public HttpClient ClientFor(TokenSubject subject)
    {
        var token = Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(subject);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    public HttpClient Operations() => ClientFor(Guid.NewGuid(), PayaniRoles.Operations);

    public HttpClient Support() => ClientFor(Guid.NewGuid(), PayaniRoles.Support);

    public static string RandomPhone() => "+9477" + RandomNumberGenerator.GetInt32(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>Integration events seen on the bus during the test run.</summary>
public sealed class EventCollector
{
    private readonly ConcurrentQueue<object> _events = new();

    public Task Add(object message)
    {
        _events.Enqueue(message);
        return Task.CompletedTask;
    }

    /// <summary>Waits (up to 15 s, the outbox delivers asynchronously) for an event that matches.</summary>
    public async Task<T> WaitForAsync<T>(Func<T, bool> match)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (_events.OfType<T>().FirstOrDefault(match) is { } found)
            {
                return found;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"No {typeof(T).Name} event arrived.");
    }
}
