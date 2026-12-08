using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Domain;

namespace Payani.Services.Domain.Tests;

public sealed class ScheduleTests
{
    private static Schedule NightBus(DaysOfWeek days = DaysOfWeek.Daily) => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus,
        new TimeOnly(21, 30), durationMinutes: 540, days, validFrom: new DateOnly(2026, 12, 1), seatPrice: 2500m, hasAirConditioning: true);

    [Fact]
    public void Trip_departure_is_converted_from_Colombo_time_to_UTC()
    {
        var trip = NightBus().CreateTrip(new DateOnly(2026, 12, 10), 49, VehicleType.Bus);

        trip.DepartureUtc.ShouldBe(new DateTime(2026, 12, 10, 16, 0, 0, DateTimeKind.Utc));
        trip.ArrivalUtc.ShouldBe(trip.DepartureUtc.AddMinutes(540));
        trip.ServiceDate.ShouldBe(new DateOnly(2026, 12, 10));
        trip.TotalSeats.ShouldBe(49);
        trip.SeatPrice.ShouldBe(2500m);
    }

    [Fact]
    public void A_schedule_does_not_create_trips_on_days_it_does_not_run()
    {
        var weekendOnly = NightBus(DaysOfWeek.Weekend);
        var wednesday = new DateOnly(2026, 12, 9);

        weekendOnly.RunsOn(wednesday).ShouldBeFalse();
        Should.Throw<DomainException>(() => weekendOnly.CreateTrip(wednesday, 49, VehicleType.Bus));
        weekendOnly.RunsOn(new DateOnly(2026, 12, 12)).ShouldBeTrue();
    }

    [Fact]
    public void No_trips_before_the_schedule_starts()
    {
        NightBus().RunsOn(new DateOnly(2026, 11, 30)).ShouldBeFalse();
    }
}

public sealed class PricingTests
{
    [Theory]
    [InlineData(PriceAdjustmentType.Percent, 10, 2500, 2750)]
    [InlineData(PriceAdjustmentType.Percent, -20, 2500, 2000)]
    [InlineData(PriceAdjustmentType.FixedAmount, 300, 2500, 2800)]
    public void Rules_adjust_the_seat_price(PriceAdjustmentType type, int value, int basePrice, int expected)
    {
        var rule = new PricingRule(Guid.NewGuid(), "Test", type, value, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), priority: 1);

        rule.Apply(basePrice).ShouldBe(expected);
    }

    [Fact]
    public void Cancellation_refund_follows_the_hours_before_departure()
    {
        var policy = new CancellationPolicy(Guid.NewGuid(), "Standard", null, isDefault: true);
        policy.AddRule(24, 90m);
        policy.AddRule(6, 50m);
        policy.AddRule(0, 0m);

        policy.RefundPercentFor(48).ShouldBe(90m);
        policy.RefundPercentFor(24).ShouldBe(90m);
        policy.RefundPercentFor(12).ShouldBe(50m);
        policy.RefundPercentFor(2).ShouldBe(0m);
        Should.Throw<DomainException>(() => policy.AddRule(6, 40m));
    }
}
