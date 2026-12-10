using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Fleet;
using Payani.Trip.Application.Listing;
using Payani.Trip.Domain;
using Payani.Trip.Infrastructure.Persistence;
using Fleet = Payani.BuildingBlocks.Contracts.Seed.DemoData.Fleet;
using T = Payani.BuildingBlocks.Contracts.Seed.DemoData.Trip;
using TripEntity = Payani.Trip.Domain.Trip;

namespace Payani.Trip.IntegrationTests;

/// <summary>The trip day in the driver app: today's trips, starting and ending a trip.</summary>
public sealed class FleetTripTests(TripApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_driver_sees_their_own_trips_and_unassigned_ones_but_not_other_drivers()
    {
        await factory.EnsureDemoTripsAsync();
        var tomorrow = DateOnly.FromDateTime(SriLankaTime.ToLocal(DateTime.UtcNow)).AddDays(1);
        using var demoDriver = factory.Driver(Fleet.Owner, Fleet.Driver);
        using var otherDriver = factory.Driver(Fleet.Owner, Guid.NewGuid());
        using var owner = factory.Owner(Fleet.Owner);

        var mine = await demoDriver.GetFromJsonAsync<List<TripListItem>>($"/api/trip/fleet/trips?date={tomorrow:yyyy-MM-dd}", Ct);
        var theirs = await otherDriver.GetFromJsonAsync<List<TripListItem>>($"/api/trip/fleet/trips?date={tomorrow:yyyy-MM-dd}", Ct);
        var all = await owner.GetFromJsonAsync<List<TripListItem>>($"/api/trip/fleet/trips?date={tomorrow:yyyy-MM-dd}", Ct);

        mine!.Count.ShouldBeGreaterThanOrEqualTo(3);
        mine.ShouldAllBe(trip => trip.DriverId == Fleet.Driver || trip.DriverId == null);
        theirs!.ShouldNotContain(trip => trip.DriverId == Fleet.Driver);
        all!.Count.ShouldBeGreaterThanOrEqualTo(mine.Count);
        all.ShouldAllBe(trip => trip.OwnerId == Fleet.Owner);

        var detail = await demoDriver.GetFromJsonAsync<FleetTripDetail>($"/api/trip/fleet/trips/{mine[0].Id}", Ct);
        detail!.Detail.Stops.Count.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task A_driver_starts_a_trip_near_departure_and_ends_it()
    {
        var ownerId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var trip = await AddTripAsync(ownerId, DateTime.UtcNow.AddHours(1));
        using var driver = factory.Driver(ownerId, driverId);

        var started = await driver.PostAsync($"/api/trip/fleet/trips/{trip.Id}/start", null, Ct);
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync(Ct));
        var running = (await started.Content.ReadFromJsonAsync<TripListItem>(Ct))!;
        running.Status.ShouldBe(TripStatus.InProgress);
        running.DriverId.ShouldBe(driverId);
        var startedEvent = await factory.Events.WaitForAsync<TripStarted>(message => message.TripId == trip.Id);
        startedEvent.DriverId.ShouldBe(driverId);
        startedEvent.OwnerId.ShouldBe(ownerId);

        var twice = await driver.PostAsync($"/api/trip/fleet/trips/{trip.Id}/start", null, Ct);
        twice.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await twice.Content.ReadAsStringAsync(Ct)).ShouldContain("trip.cannot_start");

        var ended = await driver.PostAsync($"/api/trip/fleet/trips/{trip.Id}/complete", null, Ct);
        (await ended.Content.ReadFromJsonAsync<TripListItem>(Ct))!.Status.ShouldBe(TripStatus.Completed);
        await factory.Events.WaitForAsync<TripCompleted>(message => message.TripId == trip.Id);
    }

    [Fact]
    public async Task A_trip_cannot_be_started_a_day_early_or_by_another_operator()
    {
        var ownerId = Guid.NewGuid();
        var trip = await AddTripAsync(ownerId, DateTime.UtcNow.AddDays(1));
        using var owner = factory.Owner(ownerId);
        using var stranger = factory.Driver(Guid.NewGuid(), Guid.NewGuid());

        var early = await owner.PostAsync($"/api/trip/fleet/trips/{trip.Id}/start", null, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("trip.too_early");
        (await stranger.PostAsync($"/api/trip/fleet/trips/{trip.Id}/start", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.GetAsync($"/api/trip/fleet/trips/{trip.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await factory.ClientFor(Guid.NewGuid(), "Customer").GetAsync("/api/trip/fleet/trips", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<TripEntity> AddTripAsync(Guid ownerId, DateTime departureUtc)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TripDbContext>();
        var trip = TripEntity.Create(
            Guid.NewGuid(), ownerId, T.RouteJaffnaColombo, Guid.NewGuid(), T.LayoutBus49, TripType.Bus,
            DateOnly.FromDateTime(SriLankaTime.ToLocal(departureUtc)), departureUtc, departureUtc.AddHours(8), 3200m, 49, true, VehicleType.Bus);
        db.Trips.Add(trip);
        await db.SaveChangesAsync(Ct);
        return trip;
    }
}
