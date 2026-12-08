using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Common;
using Payani.Trip.Application.Listing;
using Payani.Trip.Application.Owners;
using Payani.Trip.Application.Scheduling;
using Payani.Trip.Domain;
using Fleet = Payani.BuildingBlocks.Contracts.Seed.DemoData.Fleet;
using T = Payani.BuildingBlocks.Contracts.Seed.DemoData.Trip;

namespace Payani.Trip.IntegrationTests;

/// <summary>Owners schedule their approved vehicles, manage the generated trips, and Fleet events control who can sell.</summary>
public sealed class OwnerTripTests(TripApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Tomorrow => DateOnly.FromDateTime(SriLankaTime.ToLocal(DateTime.UtcNow)).AddDays(1);

    [Fact]
    public async Task Owner_schedules_a_van_then_trips_are_generated_priced_and_cancelled()
    {
        using var owner = factory.Owner(Fleet.Owner);

        var create = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteColomboJaffna, Fleet.SharedVan, T.LayoutVan14, TripType.SharedVan, new TimeOnly(13, 15), 420, DaysOfWeek.Daily, Tomorrow, null, 4800m, true, Fleet.Driver), Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync(Ct));
        var schedule = (await create.Content.ReadFromJsonAsync<ScheduleResponse>(Ct))!;
        schedule.VehicleRegistration.ShouldBe("NP PH-5678");
        schedule.DefaultDriverName.ShouldBe("Demo Driver");

        await factory.GenerateAsync(new GenerateTripsRequest(Tomorrow, 2, schedule.Id));
        var trips = await owner.GetFromJsonAsync<PagedResult<TripListItem>>($"/api/trip/owner/trips?scheduleId={schedule.Id}", Ct);
        trips!.Items.Count.ShouldBe(2);
        var trip = trips.Items[0];
        trip.DriverId.ShouldBe(Fleet.Driver);
        var created = await factory.Events.WaitForAsync<TripCreated>(e => e.TripId == trip.Id);
        created.FromCity.ShouldBe("Colombo");
        created.ToCity.ShouldBe("Jaffna");
        created.SeatCount.ShouldBe(14);

        var priced = await owner.PostAsJsonAsync($"/api/trip/owner/trips/{trip.Id}/price", new ChangePriceRequest(5000m), Ct);
        (await priced.Content.ReadFromJsonAsync<TripListItem>(Ct))!.SeatPrice.ShouldBe(5000m);
        var fare = await owner.PostAsJsonAsync($"/api/trip/owner/trips/{trip.Id}/fares", new SetFareRequest(T.StopColombo, T.StopVavuniya, 3000m), Ct);
        fare.StatusCode.ShouldBe(HttpStatusCode.OK, await fare.Content.ReadAsStringAsync(Ct));
        var backwards = await owner.PostAsJsonAsync($"/api/trip/owner/trips/{trip.Id}/fares", new SetFareRequest(T.StopVavuniya, T.StopColombo, 3000m), Ct);
        backwards.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var anonymous = factory.CreateClient();
        var search = await anonymous.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopColombo}&toStopId={T.StopVavuniya}&date={trip.ServiceDate:yyyy-MM-dd}", Ct);
        search!.Single(result => result.TripId == trip.Id).Fare.ShouldBe(3000m);

        var cancel = await owner.PostAsJsonAsync($"/api/trip/owner/trips/{trip.Id}/cancel", new ReasonRequest("Vehicle breakdown at Vavuniya"), Ct);
        (await cancel.Content.ReadFromJsonAsync<TripListItem>(Ct))!.Status.ShouldBe(TripStatus.Cancelled);
        (await factory.Events.WaitForAsync<TripCancelled>(e => e.TripId == trip.Id)).Reason.ShouldBe("Vehicle breakdown at Vavuniya");
        var afterCancel = await anonymous.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopColombo}&toStopId={T.StopJaffna}&date={trip.ServiceDate:yyyy-MM-dd}", Ct);
        afterCancel!.ShouldNotContain(result => result.TripId == trip.Id);
        (await owner.PostAsJsonAsync($"/api/trip/owner/trips/{trip.Id}/cancel", new ReasonRequest("Second time"), Ct)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Owner_cannot_schedule_a_layout_bigger_than_the_vehicle_or_an_unapproved_vehicle()
    {
        using var owner = factory.Owner(Fleet.Owner);

        var tooBig = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteJaffnaColombo, Fleet.PrivateVan, T.LayoutVan14, TripType.SharedVan, new TimeOnly(9, 0), 420, DaysOfWeek.Weekend, Tomorrow, null, 4500m, true, null), Ct);
        var unknownVehicle = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteJaffnaColombo, Guid.NewGuid(), T.LayoutVan14, TripType.SharedVan, new TimeOnly(9, 0), 420, DaysOfWeek.Weekend, Tomorrow, null, 4500m, true, null), Ct);
        var busAsVan = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteJaffnaColombo, Fleet.Bus, T.LayoutBus49, TripType.SharedVan, new TimeOnly(9, 0), 420, DaysOfWeek.Weekend, Tomorrow, null, 4500m, true, null), Ct);

        tooBig.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await tooBig.Content.ReadAsStringAsync(Ct)).ShouldContain("layout.vehicle_mismatch");
        unknownVehicle.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        busAsVan.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Owners_only_see_and_change_their_own_trips()
    {
        await factory.EnsureDemoTripsAsync();
        using var admin = factory.Operations();
        var demoTrip = (await admin.GetFromJsonAsync<PagedResult<TripListItem>>($"/api/trip/admin/trips?ownerId={Fleet.Owner}&status={(int)TripStatus.Scheduled}", Ct))!.Items[0];
        using var stranger = factory.Owner(Guid.NewGuid());

        (await stranger.GetAsync($"/api/trip/owner/trips/{demoTrip.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.PostAsJsonAsync($"/api/trip/owner/trips/{demoTrip.Id}/price", new ChangePriceRequest(1m), Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await stranger.GetFromJsonAsync<PagedResult<TripListItem>>("/api/trip/owner/trips", Ct))!.TotalCount.ShouldBe(0);

        // Not approved by Fleet yet, so they cannot add schedules.
        var schedule = await stranger.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteJaffnaColombo, Fleet.Bus, T.LayoutBus49, TripType.Bus, new TimeOnly(9, 0), 480, DaysOfWeek.Daily, Tomorrow, null, 3000m, true, null), Ct);
        schedule.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Fleet_approval_lets_a_new_operator_sell_and_suspension_hides_their_trips()
    {
        var ownerId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        await factory.PublishAsync(new OwnerApproved(ownerId, Guid.NewGuid(), "Kilinochchi Line", "+94771112233", Guid.NewGuid()));
        await factory.PublishAsync(new VehicleApproved(vehicleId, ownerId, "NP NA-4455", VehicleType.Bus, 49, false, Guid.NewGuid()));
        await factory.PublishAsync(new DriverApproved(driverId, ownerId, "R. Kannan", "+94774445566", Guid.NewGuid()));
        await factory.WaitUntilAsync(async db =>
            await db.Operators.AnyAsync(item => item.OwnerId == ownerId, Ct)
            && await db.FleetVehicles.AnyAsync(item => item.VehicleId == vehicleId, Ct)
            && await db.FleetDrivers.AnyAsync(item => item.DriverId == driverId, Ct));

        using var owner = factory.Owner(ownerId);
        var fleet = await owner.GetFromJsonAsync<OwnerFleetResponse>("/api/trip/owner/fleet", Ct);
        fleet!.BusinessName.ShouldBe("Kilinochchi Line");
        fleet.Vehicles.ShouldHaveSingleItem().RegistrationNumber.ShouldBe("NP NA-4455");
        fleet.Drivers.ShouldHaveSingleItem().FullName.ShouldBe("R. Kannan");

        var create = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteColomboJaffna, vehicleId, T.LayoutBus49, TripType.Bus, new TimeOnly(19, 45), 480, DaysOfWeek.Daily, Tomorrow, null, 2900m, false, driverId), Ct);
        create.StatusCode.ShouldBe(HttpStatusCode.Created, await create.Content.ReadAsStringAsync(Ct));
        var schedule = (await create.Content.ReadFromJsonAsync<ScheduleResponse>(Ct))!;
        await factory.GenerateAsync(new GenerateTripsRequest(Tomorrow, 1, schedule.Id));

        using var anonymous = factory.CreateClient();
        var url = $"/api/trip/search?fromStopId={T.StopColombo}&toStopId={T.StopJaffna}&date={Tomorrow:yyyy-MM-dd}&ac=false";
        (await anonymous.GetFromJsonAsync<List<TripSearchResult>>(url, Ct))!.ShouldContain(result => result.OperatorName == "Kilinochchi Line");

        await factory.PublishAsync(new OwnerSuspended(ownerId, Guid.NewGuid(), "Insurance lapsed", Guid.NewGuid()));
        await factory.WaitUntilAsync(async db => await db.Operators.AnyAsync(item => item.OwnerId == ownerId && !item.IsActive, Ct));

        (await anonymous.GetFromJsonAsync<List<TripSearchResult>>(url, Ct))!.ShouldNotContain(result => result.OwnerId == ownerId);
        var again = await owner.PostAsJsonAsync("/api/trip/owner/schedules",
            new CreateScheduleRequest(T.RouteColomboJaffna, vehicleId, T.LayoutBus49, TripType.Bus, new TimeOnly(22, 0), 480, DaysOfWeek.Daily, Tomorrow, null, 2900m, false, null), Ct);
        again.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Owner_api_needs_an_owner_token()
    {
        using var anonymous = factory.CreateClient();
        using var customer = factory.ClientFor(Guid.NewGuid(), PayaniRoles.Customer);

        (await anonymous.GetAsync("/api/trip/owner/schedules", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await customer.GetAsync("/api/trip/owner/schedules", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
