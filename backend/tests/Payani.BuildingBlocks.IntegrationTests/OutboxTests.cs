using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Infrastructure.Messaging;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.BuildingBlocks.IntegrationTests;

/// <summary>
/// End-to-end check of the transactional outbox: an event published inside a unit of work reaches RabbitMQ
/// only when SaveChanges commits, and is never sent when the work is abandoned.
/// </summary>
public sealed class OutboxTests(InfrastructureFixture infrastructure) : IAsyncLifetime
{
    private IHost _host = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:testdb"] = infrastructure.SqlConnectionString,
            ["ConnectionStrings:rabbitmq"] = infrastructure.RabbitMqConnectionString,
        });
        builder.Services.AddScoped<ICurrentUser>(_ => new FixedCurrentUser(Guid.NewGuid()));
        builder.Services.AddSingleton<ReceivedTrips>();

        builder.AddPayaniSqlServer<TestDbContext>("testdb");
        builder.AddPayaniMessaging<TestDbContext>("outbox-tests", bus => bus.AddConsumer<TripCreatedProbe>());

        _host = builder.Build();
        await _host.StartAsync(Token);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(CancellationToken.None);
        _host.Dispose();
    }

    [Fact]
    public async Task Event_is_delivered_after_save_changes_commits()
    {
        var tripId = Guid.NewGuid();

        await using (var scope = _host.Services.CreateAsyncScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<TestDbContext>();
            var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();

            context.Routes.Add(new TestRoute(Guid.NewGuid(), "Jaffna - Colombo"));
            await publisher.Publish(NewTrip(tripId), Token);
            await context.SaveChangesAsync(Token);
        }

        var received = _host.Services.GetRequiredService<ReceivedTrips>();
        (await received.WaitForAsync(tripId, TimeSpan.FromSeconds(30))).ShouldBeTrue("TripCreated never arrived through the outbox.");
    }

    [Fact]
    public async Task Event_is_not_delivered_when_changes_are_not_saved()
    {
        var tripId = Guid.NewGuid();

        await using (var scope = _host.Services.CreateAsyncScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IPublishEndpoint>();
            await publisher.Publish(NewTrip(tripId), Token);

            // No SaveChangesAsync: the unit of work is abandoned, so the outbox row is never written.
        }

        var received = _host.Services.GetRequiredService<ReceivedTrips>();
        (await received.WaitForAsync(tripId, TimeSpan.FromSeconds(5))).ShouldBeFalse();
    }

    private static TripCreated NewTrip(Guid tripId) => new(
        tripId,
        Guid.NewGuid(),
        Guid.NewGuid(),
        Guid.NewGuid(),
        TripType.Bus,
        "Jaffna",
        "Colombo",
        new DateTime(2026, 12, 24, 16, 0, 0, DateTimeKind.Utc),
        49,
        3200m,
        "LKR");

    public sealed class ReceivedTrips
    {
        private readonly Dictionary<Guid, TaskCompletionSource> _waiters = [];
        private readonly Lock _gate = new();

        public void Add(Guid tripId) => Get(tripId).TrySetResult();

        public async Task<bool> WaitForAsync(Guid tripId, TimeSpan timeout)
        {
            try
            {
                await Get(tripId).Task.WaitAsync(timeout);
                return true;
            }
            catch (TimeoutException)
            {
                return false;
            }
        }

        private TaskCompletionSource Get(Guid tripId)
        {
            lock (_gate)
            {
                if (!_waiters.TryGetValue(tripId, out var source))
                {
                    source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    _waiters[tripId] = source;
                }

                return source;
            }
        }
    }

    public sealed class TripCreatedProbe(ReceivedTrips received) : IConsumer<TripCreated>
    {
        public Task Consume(ConsumeContext<TripCreated> context)
        {
            received.Add(context.Message.TripId);
            return Task.CompletedTask;
        }
    }
}
