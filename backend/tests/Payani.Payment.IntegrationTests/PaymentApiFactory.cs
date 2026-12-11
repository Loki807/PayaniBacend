using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Payment.Infrastructure.Persistence;
using Payani.ServiceDefaults.Security;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Payment.IntegrationTests.PaymentApiFactory))]

namespace Payani.Payment.IntegrationTests;

/// <summary>
/// The real Payment API on a real SQL Server container, with PayHere in Simulator mode and a known merchant id and
/// secret, so tests can sign notifications the way PayHere does. RabbitMQ is the in-memory transport.
/// </summary>
public sealed class PaymentApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string MerchantId = "1211149";
    public const string MerchantSecret = "test-merchant-secret";

    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public EventCollector Events { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        _ = Server;
        var bus = Services.GetRequiredService<IBus>();
        var handle = bus.ConnectReceiveEndpoint("payment-tests-events", endpoint =>
        {
            endpoint.Handler<PaymentSucceeded>(context => Events.Add(context.Message));
            endpoint.Handler<PaymentFailed>(context => Events.Add(context.Message));
            endpoint.Handler<RefundIssued>(context => Events.Add(context.Message));
            endpoint.Handler<PaymentSettingsChanged>(context => Events.Add(context.Message));
            endpoint.Handler<BookingCommissionChanged>(context => Events.Add(context.Message));
            endpoint.Handler<PayoutPaid>(context => Events.Add(context.Message));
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
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "PaymentDb" };
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:paymentdb", sql.ConnectionString);
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
        builder.UseSetting("PayHere:Mode", "Simulator");
        builder.UseSetting("PayHere:MerchantId", MerchantId);
        builder.UseSetting("PayHere:MerchantSecret", MerchantSecret);
        builder.UseSetting("PayHere:ReturnUrl", "https://payani.test/booking/{bookingId}/done");
        builder.UseSetting("PayHere:CancelUrl", "https://payani.test/booking/{bookingId}/payment");
    }

    public HttpClient Anonymous() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public HttpClient Customer(Guid userId) => ClientFor(new TokenSubject(userId, RandomPhone(), [PayaniRoles.Customer]));

    public HttpClient Finance() => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Finance]));

    public HttpClient Owner(Guid ownerId) => ClientFor(new TokenSubject(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Owner], OwnerId: ownerId));

    public HttpClient ClientFor(TokenSubject subject)
    {
        var token = Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(subject);
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        return client;
    }

    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    public async Task WaitUntilAsync(Func<PaymentDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<PaymentDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not consumed in time.");
    }

    public static string RandomPhone() => "+9477" + RandomNumberGenerator.GetInt32(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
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
