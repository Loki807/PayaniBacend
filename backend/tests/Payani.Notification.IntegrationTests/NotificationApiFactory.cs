using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Notification.Application;
using Payani.Notification.Infrastructure.Persistence;
using Payani.ServiceDefaults.Security;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Notification.IntegrationTests.NotificationApiFactory))]

namespace Payani.Notification.IntegrationTests;

/// <summary>
/// The real Notification API on a real SQL Server container (needs Docker). RabbitMQ is the in-memory transport and
/// the SMS, push and e-mail providers are in-memory fakes that record what would have been sent.
/// </summary>
public sealed class NotificationApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string WebBaseUrl = "https://payani.test";

    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public FakeSms Sms { get; } = new();

    public FakePush Push { get; } = new();

    public FakeEmail Email { get; } = new();

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();
        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "NotifyDb" };
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:notifydb", sql.ConnectionString);
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
        builder.UseSetting("Notifications:WebBaseUrl", WebBaseUrl);
        builder.UseSetting("Sms:Provider", "Log");
        builder.UseSetting("Email:Provider", "Log");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISmsSender>();
            services.RemoveAll<IPushSender>();
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<ISmsSender>(Sms);
            services.AddSingleton<IPushSender>(Push);
            services.AddSingleton<IEmailSender>(Email);
        });
    }

    public HttpClient ClientFor(TokenSubject subject)
    {
        var client = CreateClient();
        var token = Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(subject).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public static TokenSubject Customer(Guid? userId = null) => new(userId ?? Guid.NewGuid(), RandomPhone(), [PayaniRoles.Customer]);

    public static TokenSubject Admin() => new(Guid.NewGuid(), RandomPhone(), [PayaniRoles.Operations]);

    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    public async Task<T> InScopeAsync<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public async Task WaitUntilAsync(Func<NotificationDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<NotificationDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not handled in time.");
    }

    public static string RandomPhone() => "+9477" + RandomNumberGenerator.GetInt32(1_000_000, 9_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);

    public static string RandomPushToken() => $"ExponentPushToken[{Convert.ToHexString(RandomNumberGenerator.GetBytes(11))}]";
}

public sealed class FakeSms : ISmsSender
{
    private readonly ConcurrentQueue<(string Phone, string Text)> _sent = new();
    private readonly ConcurrentDictionary<string, int> _failuresLeft = new();

    public IReadOnlyList<(string Phone, string Text)> SentTo(string phone) => _sent.Where(item => item.Phone == phone).ToList();

    /// <summary>The next <paramref name="times"/> messages to <paramref name="phone"/> fail.</summary>
    public void FailNext(string phone, int times) => _failuresLeft[phone] = times;

    public Task<DeliveryResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        if (_failuresLeft.TryGetValue(phoneNumber, out var left) && left > 0)
        {
            _failuresLeft[phoneNumber] = left - 1;
            return Task.FromResult(DeliveryResult.Failed("Text.lk 500: test failure"));
        }

        _sent.Enqueue((phoneNumber, text));
        return Task.FromResult(DeliveryResult.Sent("sms-" + Guid.NewGuid().ToString("N")[..8]));
    }
}

public sealed class FakePush : IPushSender
{
    private readonly ConcurrentQueue<PushMessage> _sent = new();
    private readonly ConcurrentDictionary<string, bool> _gone = new();

    public IReadOnlyList<PushMessage> SentTo(string token) => _sent.Where(item => item.Token == token).ToList();

    /// <summary>Expo answers DeviceNotRegistered for this token.</summary>
    public void Uninstall(string token) => _gone[token] = true;

    public Task<IReadOnlyList<DeliveryResult>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken cancellationToken)
    {
        var results = new List<DeliveryResult>();
        foreach (var message in messages)
        {
            if (_gone.ContainsKey(message.Token))
            {
                results.Add(DeliveryResult.Gone("\"" + message.Token + "\" is not a registered push notification recipient"));
                continue;
            }

            _sent.Enqueue(message);
            results.Add(DeliveryResult.Sent("ticket-" + Guid.NewGuid().ToString("N")[..8]));
        }

        return Task.FromResult<IReadOnlyList<DeliveryResult>>(results);
    }
}

public sealed class FakeEmail : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public IReadOnlyList<EmailMessage> SentTo(string address) => _sent.Where(item => item.To == address).ToList();

    public Task<DeliveryResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return Task.FromResult(DeliveryResult.Sent("<" + Guid.NewGuid().ToString("N") + "@test>"));
    }
}
