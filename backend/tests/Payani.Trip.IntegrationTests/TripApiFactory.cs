using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.ServiceDefaults.Security;
using Payani.Trip.Application.Scheduling;
using Payani.Trip.Infrastructure.Persistence;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Trip.IntegrationTests.TripApiFactory))]

namespace Payani.Trip.IntegrationTests;

/// <summary>
/// The real Trip API on a real SQL Server container (needs Docker). RabbitMQ is replaced by the in-memory
/// transport (Fleet events are published straight onto it) and the Hangfire server is off; TripCreated and
/// TripCancelled events are collected so tests can check them.
/// </summary>
public sealed class TripApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public EventCollector Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        _ = Server;
        var bus = Services.GetRequiredService<IBus>();
        var handle = bus.ConnectReceiveEndpoint("trip-tests-events", endpoint =>
        {
            endpoint.Handler<TripCreated>(context => Events.Add(context.Message));
            endpoint.Handler<TripCancelled>(context => Events.Add(context.Message));
            endpoint.Handler<TripStarted>(context => Events.Add(context.Message));
            endpoint.Handler<TripCompleted>(context => Events.Add(context.Message));
        });
        await handle.Ready;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "TripDb",
        };

        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:tripdb", sql.ConnectionString);
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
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

    public HttpClient Owner(Guid ownerId) => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Owner], OwnerId: ownerId));

    public HttpClient Driver(Guid ownerId, Guid driverId) => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Driver], OwnerId: ownerId, DriverId: driverId));

    private readonly SemaphoreSlim _generateLock = new(1, 1);
    private bool _demoTripsGenerated;

    /// <summary>Generates trips from the seeded schedules for today and the next two days (once per test run).</summary>
    public async Task EnsureDemoTripsAsync()
    {
        await _generateLock.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            if (_demoTripsGenerated)
            {
                return;
            }

            using var admin = Operations();
            var response = await admin.PostAsJsonAsync("/api/trip/admin/trips/generate", new GenerateTripsRequest(null, 3), TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            _demoTripsGenerated = true;
        }
        finally
        {
            _generateLock.Release();
        }
    }

    /// <summary>Runs the generator through the admin API, one call at a time (two runs at once would race on the same dates).</summary>
    public async Task<GenerateTripsResult> GenerateAsync(GenerateTripsRequest request)
    {
        await _generateLock.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            using var admin = Operations();
            var response = await admin.PostAsJsonAsync("/api/trip/admin/trips/generate", request, TestContext.Current.CancellationToken);
            response.EnsureSuccessStatusCode();
            return (await response.Content.ReadFromJsonAsync<GenerateTripsResult>(TestContext.Current.CancellationToken))!;
        }
        finally
        {
            _generateLock.Release();
        }
    }

    /// <summary>Publishes a Fleet Service event on the in-memory bus, as Fleet would after an admin decision.</summary>
    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    /// <summary>Waits until the consumer has stored what the event carried.</summary>
    public async Task WaitUntilAsync(Func<TripDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<TripDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not consumed in time.");
    }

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
