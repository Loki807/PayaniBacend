using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Domain;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Contracts.Trips;
using Payani.ServiceDefaults.Security;
using Testcontainers.MsSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(Payani.Booking.IntegrationTests.BookingApiFactory))]

namespace Payani.Booking.IntegrationTests;

/// <summary>
/// The real Booking API on real SQL Server and Redis containers (needs Docker). Trip Service is replaced by
/// <see cref="FakeTripCatalog"/>, RabbitMQ by the in-memory transport, and the Hangfire server is off. Events
/// Booking publishes are collected so tests can check them.
/// </summary>
public sealed class BookingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    public FakeTripCatalog Trips { get; } = new();

    public EventCollector Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _redis.StartAsync());
        _ = Server;
        var bus = Services.GetRequiredService<IBus>();
        var handle = bus.ConnectReceiveEndpoint("booking-tests-events", endpoint =>
        {
            endpoint.Handler<SeatsHeld>(context => Events.Add(context.Message));
            endpoint.Handler<BookingCreated>(context => Events.Add(context.Message));
            endpoint.Handler<BookingConfirmed>(context => Events.Add(context.Message));
            endpoint.Handler<BookingCancelled>(context => Events.Add(context.Message));
            endpoint.Handler<BookingCashCollected>(context => Events.Add(context.Message));
        });
        await handle.Ready;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
        await _redis.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "BookingDb" };
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:bookingdb", sql.ConnectionString);
        builder.UseSetting("ConnectionStrings:redis", _redis.GetConnectionString());
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
        builder.ConfigureTestServices(services => services.AddSingleton<ITripCatalog>(provider =>
        {
            Trips.UseHttpContext(provider.GetRequiredService<IHttpContextAccessor>());
            return Trips;
        }));
    }

    public HttpClient Anonymous() => CreateClient();

    public HttpClient Customer(Guid? userId = null) => ClientFor(new TokenSubject(userId ?? Guid.NewGuid(), RandomPhone(), [PayaniRoles.Customer]));

    public HttpClient Owner(Guid ownerId) => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Owner], "Demo Owner", ownerId));

    public HttpClient Driver(Guid ownerId, Guid? driverId = null) => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Driver], "Demo Driver", ownerId, driverId ?? Guid.NewGuid()));

    public HttpClient Operations() => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Operations]));

    public HttpClient Finance() => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Finance]));

    public HttpClient ClientFor(TokenSubject subject)
    {
        var token = Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(subject);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    public async Task WaitUntilAsync(Func<BookingDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<BookingDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not consumed in time.");
    }

    public static string RandomPhone() => "+9477" + RandomNumberGenerator.GetInt32(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Trip Service, served from memory. Each test adds its own trip so tests never share seats; airport transfer rates
/// and owner fleets are added the same way.
/// </summary>
public sealed class FakeTripCatalog : ITripCatalog
{
    private readonly ConcurrentDictionary<Guid, TripSegmentQuote> _trips = new();
    private readonly ConcurrentDictionary<Guid, TransferRateInfo> _rates = new();
    private readonly ConcurrentDictionary<Guid, OwnerFleetInfo> _fleets = new();
    private IHttpContextAccessor? _http;

    public static readonly RefundRule[] HireRules = [new(24, 80m), new(0, 0m)];

    internal void UseHttpContext(IHttpContextAccessor http) => _http = http;

    public TransferRateInfo AddTransferRate(Guid airportStopId, decimal price = 9500m, int maxPassengers = 6)
    {
        var rate = new TransferRateInfo(Guid.NewGuid(), Guid.NewGuid(), "Palaly Cabs", airportStopId, "Jaffna town", VehicleType.Van, maxPassengers, true, price);
        _rates[rate.Id] = rate;
        return rate;
    }

    public OwnerFleetInfo AddFleet(Guid ownerId, int seats = 14, bool active = true)
    {
        var fleet = new OwnerFleetInfo(ownerId, "North Star Travels", active, [new OwnerVehicleInfo(Guid.NewGuid(), "NP PH-" + RandomNumberGenerator.GetInt32(1000, 9999), VehicleType.Van, seats, true, true)]);
        _fleets[ownerId] = fleet;
        return fleet;
    }

    public Task<Result<IReadOnlyList<TransferRateInfo>>> TransferRatesAsync(Guid airportStopId, int passengers, string languageCode, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<TransferRateInfo>>(_rates.Values.Where(rate => rate.AirportStopId == airportStopId && rate.MaxPassengers >= passengers).ToList()));

    public Task<Result<IReadOnlyList<RefundRule>>> RefundRulesAsync(TripType tripType, CancellationToken cancellationToken) =>
        Task.FromResult(Result.Success<IReadOnlyList<RefundRule>>(HireRules));

    /// <summary>Like Trip Service, answers for the owner in the caller's token.</summary>
    public Task<Result<OwnerFleetInfo>> OwnerFleetAsync(CancellationToken cancellationToken)
    {
        var claim = _http?.HttpContext?.User.FindFirst(PayaniClaimTypes.OwnerId)?.Value;
        return Task.FromResult(Guid.TryParse(claim, out var ownerId) && _fleets.TryGetValue(ownerId, out var fleet)
            ? Result.Success(fleet)
            : Result.Failure<OwnerFleetInfo>(Error.Forbidden("operator.not_approved", "Not an owner.")));
    }

    public static readonly QuoteRefundRule[] DefaultRules = [new(24, 90m), new(6, 50m), new(0, 0m)];

    public TripSegmentQuote AddTrip(int seats = 12, decimal fare = 3200m, DateTime? departureUtc = null, bool bookable = true, IReadOnlyList<string>? ladiesOnly = null, Guid? ownerId = null)
    {
        var departure = departureUtc ?? DateTime.UtcNow.AddDays(3);
        var pickup = new QuotePoint(Guid.NewGuid(), "Pettah bus stand", "Near the clock tower");
        var quote = new TripSegmentQuote(
            Guid.NewGuid(), Guid.NewGuid(), "Colombo to Jaffna (A9)", ownerId ?? Guid.NewGuid(), "Yarl Express", TripType.Bus, VehicleType.Bus, bookable,
            new QuoteStop(Guid.NewGuid(), "CMB", "Colombo", [pickup]),
            new QuoteStop(Guid.NewGuid(), "JAF", "Jaffna", [new QuotePoint(Guid.NewGuid(), "Jaffna bus stand", null)]),
            departure, departure, departure.AddHours(8), fare, 50m, "LKR", seats,
            Enumerable.Range(1, seats).Select(number => new QuoteSeat(number.ToString(System.Globalization.CultureInfo.InvariantCulture), ladiesOnly?.Contains(number.ToString(System.Globalization.CultureInfo.InvariantCulture)) == true)).ToList(),
            DefaultRules);
        _trips[quote.TripId] = quote;
        return quote;
    }

    public Task<Result<TripSegmentQuote>> QuoteAsync(Guid tripId, Guid? fromStopId, Guid? toStopId, string languageCode, CancellationToken cancellationToken) =>
        Task.FromResult(_trips.TryGetValue(tripId, out var quote)
            ? Result.Success(quote)
            : Result.Failure<TripSegmentQuote>(Error.NotFound("trip.not_found", "Trip was not found.")));
}

public sealed class EventCollector
{
    private readonly ConcurrentQueue<object> _events = new();

    public Task Add(object message)
    {
        _events.Enqueue(message);
        return Task.CompletedTask;
    }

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

    public IReadOnlyList<T> All<T>() => _events.OfType<T>().ToList();
}

/// <summary>A clock set to a fixed time, for running the expiry job "later".</summary>
public sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}
