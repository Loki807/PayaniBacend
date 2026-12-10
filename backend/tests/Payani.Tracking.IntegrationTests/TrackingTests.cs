using System.Net;
using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Tracking.Application;
using Payani.Tracking.Domain;
using Payani.Tracking.Infrastructure.Persistence;

namespace Payani.Tracking.IntegrationTests;

public sealed class TrackingTests(TrackingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_booked_passenger_watches_the_driver_positions_live()
    {
        var ownerId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        var passenger = TrackingApiFactory.Customer();
        factory.Bookings.Book(passenger.UserId, tripId);
        await StartAsync(tripId, ownerId);

        await using var watcher = await factory.ConnectAsync(passenger);
        var positions = Channel.CreateUnbounded<TripPositionMessage>();
        watcher.On<TripPositionMessage>("Position", position => positions.Writer.TryWrite(position));
        var state = await watcher.InvokeAsync<TripLiveState>("Watch", tripId, Ct);
        state.Status.ShouldBe(TrackingStatus.InProgress);

        using var driver = factory.ClientFor(TrackingApiFactory.Driver(ownerId));
        var now = DateTime.UtcNow;
        var upload = await driver.PostAsJsonAsync($"/api/tracking/trips/{tripId}/positions", new PositionBatch(
        [
            new PositionFix(9.661498m, 80.025543m, 42.5m, 180m, 8m, now.AddSeconds(-20)),
            new PositionFix(9.660100m, 80.026000m, 45m, 182m, 6m, now.AddSeconds(-10)),
        ]), Ct);
        upload.StatusCode.ShouldBe(HttpStatusCode.OK, await upload.Content.ReadAsStringAsync(Ct));
        (await upload.Content.ReadFromJsonAsync<PositionBatchResult>(Ct))!.Accepted.ShouldBe(2);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        var pushed = await positions.Reader.ReadAsync(timeout.Token);
        pushed.Latitude.ShouldBe(9.660100m);
        pushed.SpeedKmh.ShouldBe(45m);

        using var http = factory.ClientFor(passenger);
        var live = await http.GetFromJsonAsync<TripLiveState>($"/api/tracking/trips/{tripId}", Ct);
        live!.Longitude.ShouldBe(80.026000m);

        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<TrackingDbContext>().LocationPoints.CountAsync(point => point.TripId == tripId, Ct)).ShouldBe(2);
    }

    [Fact]
    public async Task Someone_not_booked_on_the_trip_cannot_follow_it()
    {
        var tripId = Guid.NewGuid();
        await StartAsync(tripId, Guid.NewGuid());
        var stranger = TrackingApiFactory.Customer();

        using var http = factory.ClientFor(stranger);
        (await http.GetAsync($"/api/tracking/trips/{tripId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        await using var connection = await factory.ConnectAsync(stranger);
        var refused = await Should.ThrowAsync<HubException>(() => connection.InvokeAsync<TripLiveState>("Watch", tripId, Ct));
        refused.Message.ShouldContain("tracking.forbidden");

        using var admin = factory.ClientFor(TrackingApiFactory.Admin());
        (await admin.GetAsync($"/api/tracking/trips/{tripId}", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await admin.GetFromJsonAsync<List<TripLiveState>>("/api/tracking/admin/running", Ct))!.ShouldContain(trip => trip.TripId == tripId);
    }

    [Fact]
    public async Task Positions_are_refused_before_the_start_after_the_end_and_from_another_operator()
    {
        var ownerId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        using var driver = factory.ClientFor(TrackingApiFactory.Driver(ownerId));
        var fix = new PositionBatch([new PositionFix(6.9271m, 79.8612m, null, null, null, DateTime.UtcNow)]);

        var early = await driver.PostAsJsonAsync($"/api/tracking/trips/{tripId}/positions", fix, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("tracking.not_started");

        await StartAsync(tripId, ownerId);
        using var stranger = factory.ClientFor(TrackingApiFactory.Driver(Guid.NewGuid()));
        (await stranger.PostAsJsonAsync($"/api/tracking/trips/{tripId}/positions", fix, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var passenger = TrackingApiFactory.Customer();
        factory.Bookings.Book(passenger.UserId, tripId);
        await using var watcher = await factory.ConnectAsync(passenger);
        var statuses = Channel.CreateUnbounded<TripLiveState>();
        watcher.On<TripLiveState>("Status", state => statuses.Writer.TryWrite(state));
        await watcher.InvokeAsync<TripLiveState>("Watch", tripId, Ct);

        await factory.PublishAsync(new TripCompleted(tripId, ownerId, null, TripType.Bus, DateTime.UtcNow));
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        (await statuses.Reader.ReadAsync(timeout.Token)).Status.ShouldBe(TrackingStatus.Completed);

        var late = await driver.PostAsJsonAsync($"/api/tracking/trips/{tripId}/positions", fix, Ct);
        late.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await late.Content.ReadAsStringAsync(Ct)).ShouldContain("tracking.not_running");
    }

    [Fact]
    public async Task A_bad_position_is_rejected_and_old_history_is_purged()
    {
        var ownerId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        await StartAsync(tripId, ownerId);
        using var driver = factory.ClientFor(TrackingApiFactory.Driver(ownerId));

        var invalid = await driver.PostAsJsonAsync($"/api/tracking/trips/{tripId}/positions", new PositionBatch([new PositionFix(95m, 80m, null, null, null, DateTime.UtcNow)]), Ct);
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TrackingDbContext>();
        db.LocationPoints.Add(new LocationPoint(tripId, Guid.NewGuid(), 9.6m, 80m, null, null, null, DateTime.UtcNow.AddDays(-40), DateTime.UtcNow.AddDays(-40)));
        await db.SaveChangesAsync(Ct);

        var deleted = await scope.ServiceProvider.GetRequiredService<TrackingService>().PurgeHistoryAsync(Ct);

        deleted.ShouldBeGreaterThanOrEqualTo(1);
        (await db.LocationPoints.CountAsync(point => point.TripId == tripId, Ct)).ShouldBe(0);
    }

    private async Task StartAsync(Guid tripId, Guid ownerId)
    {
        await factory.PublishAsync(new TripStarted(tripId, ownerId, Guid.NewGuid(), null, TripType.Bus, DateTime.UtcNow.AddMinutes(-5)));
        await factory.WaitUntilAsync(db => db.Trips.AnyAsync(trip => trip.TripId == tripId && trip.Status == TrackingStatus.InProgress, Ct));
    }
}
