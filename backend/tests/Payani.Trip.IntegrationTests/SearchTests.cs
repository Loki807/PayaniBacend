using System.Net;
using System.Net.Http.Json;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Catalog;
using Payani.Trip.Application.Scheduling;
using T = Payani.BuildingBlocks.Contracts.Seed.DemoData.Trip;

namespace Payani.Trip.IntegrationTests;

/// <summary>Public search on the seeded A9 routes, after trips are generated from the demo schedules.</summary>
public sealed class SearchTests(TripApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateOnly Tomorrow => DateOnly.FromDateTime(SriLankaTime.ToLocal(DateTime.UtcNow)).AddDays(1);

    [Fact]
    public async Task Search_finds_the_demo_bus_and_van_from_Jaffna_to_Colombo()
    {
        await factory.EnsureDemoTripsAsync();
        using var client = factory.CreateClient();

        var results = (await client.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopJaffna}&toStopId={T.StopColombo}&date={Tomorrow:yyyy-MM-dd}", Ct))!;

        results.Select(result => result.TripType).ShouldBe([TripType.SharedVan, TripType.Bus], ignoreOrder: true);
        results.ShouldAllBe(result => result.OperatorName == "Yarl Express" && result.Currency == "LKR" && result.BookingFeePerSeat > 0);
        results.ShouldAllBe(result => DateOnly.FromDateTime(result.DepartureLocal.DateTime) == Tomorrow);
        results.ShouldBeInOrder(SortDirection.Ascending, Comparer<TripSearchResult>.Create((a, b) => a.DepartureUtc.CompareTo(b.DepartureUtc)));
    }

    [Fact]
    public async Task Search_for_part_of_the_route_gives_times_at_the_passengers_stops_and_a_lower_fare()
    {
        await factory.EnsureDemoTripsAsync();
        using var client = factory.CreateClient();

        var results = await client.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopVavuniya}&toStopId={T.StopColombo}&date={Tomorrow:yyyy-MM-dd}", Ct);

        results.ShouldNotBeEmpty();
        foreach (var result in results!)
        {
            var trip = await client.GetFromJsonAsync<TripDetail>($"/api/trip/trips/{result.TripId}", Ct);
            var vavuniya = trip!.Stops.Single(stop => stop.Stop.Id == T.StopVavuniya);
            result.DepartureUtc.ShouldBe(vavuniya.TimeUtc);
            result.DepartureUtc.ShouldBeGreaterThan(trip.DepartureUtc);
            result.ArrivalUtc.ShouldBe(trip.ArrivalUtc);
            result.Fare.ShouldBeLessThan(trip.SeatPrice);
            (result.Fare % 10).ShouldBe(0m);
            DateOnly.FromDateTime(result.DepartureLocal.DateTime).ShouldBe(Tomorrow);
        }
    }

    [Fact]
    public async Task Stop_names_follow_the_requested_language()
    {
        await factory.EnsureDemoTripsAsync();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("si-LK");

        var tamil = await client.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopJaffna}&toStopId={T.StopColombo}&date={Tomorrow:yyyy-MM-dd}&lang=ta", Ct);
        var sinhala = await client.GetFromJsonAsync<List<StopResponse>>("/api/trip/stops?search=JAF", Ct);

        tamil![0].To.Name.ShouldBe("கொழும்பு");
        sinhala!.Single(stop => stop.Code == "JAF").Name.ShouldBe("යාපනය");
    }

    [Fact]
    public async Task Searching_from_a_stop_to_itself_is_refused()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"/api/trip/search?fromStopId={T.StopJaffna}&toStopId={T.StopJaffna}&date={Tomorrow:yyyy-MM-dd}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Trip_detail_has_stops_pickup_points_seat_layout_and_refund_policy()
    {
        await factory.EnsureDemoTripsAsync();
        using var client = factory.CreateClient();
        var bus = (await client.GetFromJsonAsync<List<TripSearchResult>>(
            $"/api/trip/search?fromStopId={T.StopJaffna}&toStopId={T.StopColombo}&date={Tomorrow:yyyy-MM-dd}&tripType={(int)TripType.Bus}", Ct))!.Single();

        var trip = await client.GetFromJsonAsync<TripDetail>($"/api/trip/trips/{bus.TripId}", Ct);

        trip!.IsBookable.ShouldBeTrue();
        trip.Stops[0].Stop.Id.ShouldBe(T.StopJaffna);
        trip.Stops[^1].Stop.Id.ShouldBe(T.StopColombo);
        trip.Stops[0].PickupPoints.Count.ShouldBe(3);
        trip.SeatLayout.SeatCount.ShouldBe(trip.TotalSeats);
        trip.SeatLayout.Cells.Count(cell => cell.IsBookable).ShouldBe(49);
        trip.CancellationPolicy.ShouldNotBeNull();
        trip.CancellationPolicy.Rules.ShouldNotBeEmpty();
        trip.VehicleRegistration.ShouldBe("NP ND-1234");
    }

    [Fact]
    public async Task Route_pages_are_found_by_slug()
    {
        using var client = factory.CreateClient();

        var route = await client.GetFromJsonAsync<RouteDetail>("/api/trip/routes/jaffna-to-colombo", Ct);

        route!.Route.From.Id.ShouldBe(T.StopJaffna);
        route.Stops.Count.ShouldBeGreaterThan(2);
        (await client.GetAsync("/api/trip/routes/nowhere-to-nowhere", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Airport_transfers_are_listed_cheapest_first()
    {
        using var client = factory.CreateClient();

        var options = await client.GetFromJsonAsync<List<TransferOption>>($"/api/trip/transfers?airportStopId={T.AirportBia}&passengers=4", Ct);

        options!.Count.ShouldBeGreaterThanOrEqualTo(2);
        options.Select(option => option.Price).ShouldBeInOrder(SortDirection.Ascending);
        options.ShouldAllBe(option => option.OperatorName == "Yarl Express" && option.MaxPassengers >= 4);
    }

    [Fact]
    public async Task Generating_again_creates_nothing_new()
    {
        await factory.EnsureDemoTripsAsync();

        var again = await factory.GenerateAsync(new GenerateTripsRequest(null, 3, T.ScheduleNightBusJaffnaColombo));

        again.TripsCreated.ShouldBe(0);
    }
}
