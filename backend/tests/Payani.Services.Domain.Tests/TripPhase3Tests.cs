using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Common;
using Payani.Trip.Domain;

namespace Payani.Services.Domain.Tests;

public sealed class RouteEditingTests
{
    private static readonly Guid Jaffna = Guid.NewGuid();
    private static readonly Guid Vavuniya = Guid.NewGuid();
    private static readonly Guid Colombo = Guid.NewGuid();

    private static Route A9() => new(Guid.NewGuid(), "jaf-cmb", "Jaffna-To-Colombo", "Jaffna to Colombo", Jaffna, Colombo, 396m, 480);

    [Fact]
    public void SetStops_replaces_the_stops_in_travel_order()
    {
        var route = A9();
        route.SetStops([(Jaffna, 0, 0m, true, false), (Colombo, 480, 396m, false, true)]);

        route.SetStops([(Jaffna, 0, 0m, true, false), (Vavuniya, 150, 145m, true, true), (Colombo, 480, 396m, false, true)]);

        route.Stops.Select(stop => (stop.StopId, stop.Sequence)).ShouldBe([(Jaffna, 1), (Vavuniya, 2), (Colombo, 3)]);
        route.Code.ShouldBe("JAF-CMB");
        route.Slug.ShouldBe("jaffna-to-colombo");
    }

    [Fact]
    public void SetStops_needs_the_origin_first_and_the_destination_last_in_increasing_order()
    {
        var route = A9();

        Should.Throw<DomainException>(() => route.SetStops([(Vavuniya, 0, 0m, true, true), (Colombo, 480, 396m, false, true)]));
        Should.Throw<DomainException>(() => route.SetStops([(Jaffna, 0, 0m, true, false), (Vavuniya, 150, 145m, true, true)]));
        Should.Throw<DomainException>(() => route.SetStops([(Jaffna, 0, 0m, true, false), (Vavuniya, 150, 145m, true, true), (Colombo, 100, 396m, false, true)]));
    }

    [Fact]
    public void Update_rejects_empty_values()
    {
        var route = A9();

        route.Update("A9 Express", 400m, 470);

        route.Name.ShouldBe("A9 Express");
        Should.Throw<DomainException>(() => route.Update(" ", 400m, 470));
        Should.Throw<DomainException>(() => route.Update("A9", 0m, 470));
    }
}

public sealed class ScheduleUpdateTests
{
    private static Schedule Van() => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.SharedVan,
        new TimeOnly(6, 0), 420, DaysOfWeek.Daily, new DateOnly(2026, 12, 1), 4500m, true);

    [Fact]
    public void Update_changes_future_trips_and_checks_the_values()
    {
        var schedule = Van();

        schedule.Update(new TimeOnly(5, 30), 400, DaysOfWeek.Weekdays, 4700m, false, new DateOnly(2027, 3, 31));

        schedule.CreateTrip(new DateOnly(2026, 12, 14), 14, VehicleType.Van).DepartureUtc.ShouldBe(new DateTime(2026, 12, 14, 0, 0, 0, DateTimeKind.Utc));
        schedule.RunsOn(new DateOnly(2026, 12, 12)).ShouldBeFalse();
        schedule.RunsOn(new DateOnly(2027, 4, 1)).ShouldBeFalse();
        Should.Throw<DomainException>(() => schedule.Update(new TimeOnly(5, 30), 400, DaysOfWeek.None, 4700m, false, null));
        Should.Throw<DomainException>(() => schedule.Update(new TimeOnly(5, 30), 400, DaysOfWeek.Daily, 4700m, false, new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void Schedules_are_only_for_buses_and_shared_vans()
    {
        Should.Throw<DomainException>(() => new Schedule(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.PrivateHire,
            new TimeOnly(6, 0), 420, DaysOfWeek.Daily, new DateOnly(2026, 12, 1), 4500m, true));
    }
}

public sealed class FleetCopyTests
{
    [Fact]
    public void Operator_and_vehicle_are_switched_off_by_suspension_and_back_on_by_approval()
    {
        var now = new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);
        var operatorRow = new Operator(Guid.NewGuid(), "Yarl Express", now);
        var vehicle = new FleetVehicle(Guid.NewGuid(), operatorRow.OwnerId, "NP ND-1234", VehicleType.Bus, 49, true, now);

        operatorRow.Suspend(now.AddDays(1));
        vehicle.Suspend(now.AddDays(1));
        operatorRow.IsActive.ShouldBeFalse();
        vehicle.IsActive.ShouldBeFalse();

        operatorRow.Approve("Yarl Express Ltd", now.AddDays(2));
        vehicle.Approve("NP ND-1234", VehicleType.Bus, 45, true, now.AddDays(2));
        operatorRow.IsActive.ShouldBeTrue();
        operatorRow.BusinessName.ShouldBe("Yarl Express Ltd");
        vehicle.SeatCount.ShouldBe(45);
    }

    [Fact]
    public void Transfer_rates_can_be_switched_off_and_on()
    {
        var rate = new TransferRate(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, "Jaffna town", VehicleType.Van, 8, 38000m, true);

        rate.Deactivate();
        rate.IsActive.ShouldBeFalse();
        rate.Activate();
        rate.IsActive.ShouldBeTrue();
        Should.Throw<DomainException>(() => rate.ChangePrice(0m));
    }

    [Fact]
    public void Only_one_policy_rule_per_hour_mark_and_refunds_follow_the_hours_left()
    {
        var policy = new CancellationPolicy(Guid.NewGuid(), "Standard", null, isDefault: false);
        policy.AddRule(24, 100m);
        policy.AddRule(6, 50m);
        policy.MakeDefault(true);

        policy.IsDefault.ShouldBeTrue();
        policy.RefundPercentFor(30).ShouldBe(100m);
        policy.RefundPercentFor(10).ShouldBe(50m);
        policy.RefundPercentFor(2).ShouldBe(0m);
        Should.Throw<DomainException>(() => policy.AddRule(24, 80m));
    }
}

public sealed class SegmentMathTests
{
    private static readonly DateTime Departure = new(2026, 12, 24, 16, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Times_at_stops_are_scaled_to_the_trips_own_duration()
    {
        // Route says 480 minutes, this trip is scheduled for 540: a stop at 240 minutes is reached after 270.
        SegmentMath.TimeAtStop(Departure, Departure.AddMinutes(540), 240, 480).ShouldBe(Departure.AddMinutes(270));
        SegmentMath.TimeAtStop(Departure, Departure.AddMinutes(540), 480, 480).ShouldBe(Departure.AddMinutes(540));
        SegmentMath.TimeAtStop(Departure, Departure.AddMinutes(540), 0, 480).ShouldBe(Departure);
    }

    [Theory]
    [InlineData(0, 396, 3200)]
    [InlineData(145, 396, 2030)]
    [InlineData(0, 1, 10)]
    public void Part_route_fares_are_shared_by_distance_and_rounded_up_to_10_rupees(double fromKm, double toKm, double expected)
    {
        SegmentMath.Fare(3200m, null, (decimal)fromKm, (decimal)toKm, 396m).ShouldBe((decimal)expected);
    }

    [Fact]
    public void An_owner_set_fare_wins()
    {
        SegmentMath.Fare(3200m, 1800m, 145m, 396m, 396m).ShouldBe(1800m);
    }
}
