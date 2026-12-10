using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Fleet;
using Payani.Booking.Application.Hire;
using Payani.Booking.Application.Holds;
using Payani.Booking.Domain;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.IntegrationTests;

[Collection(BookingCollection.Name)]
public sealed class FleetAndHireTests(BookingApiFactory factory)
{
    private static readonly Guid PalalyAirport = Guid.Parse("30000000-0000-4000-8000-0000000000aa");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_driver_boards_passengers_by_qr_marks_no_shows_and_takes_the_cash()
    {
        var trip = factory.Trips.AddTrip(seats: 6);
        using var customer = factory.Customer();
        var booking = await BookAsync(customer, trip, PaymentMethod.CashToDriver, "1", "2");
        using var driver = factory.Driver(trip.OwnerId);

        var manifest = await driver.GetFromJsonAsync<TripManifest>($"/api/booking/fleet/trips/{trip.TripId}/passengers", Ct);
        manifest!.Passengers.ShouldBe(2);
        manifest.Waiting.ShouldBe(2);
        manifest.CashToCollect.ShouldBe(booking.TotalAmount);

        var first = booking.Passengers.Single(passenger => passenger.SeatNumber == "1");
        var scan = await driver.PostAsJsonAsync($"/api/booking/fleet/trips/{trip.TripId}/scan", new ScanTicketRequest(first.Ticket!.QrPayload), Ct);
        scan.StatusCode.ShouldBe(HttpStatusCode.OK, await scan.Content.ReadAsStringAsync(Ct));
        var scanned = (await scan.Content.ReadFromJsonAsync<ScanResult>(Ct))!;
        scanned.Passenger.Status.ShouldBe(PassengerStatus.Boarded);
        scanned.CashDue.ShouldBe(booking.TotalAmount);
        scanned.OtherPassengersOnBooking.ShouldBe(1);

        var again = await driver.PostAsJsonAsync($"/api/booking/fleet/trips/{trip.TripId}/scan", new ScanTicketRequest(first.Ticket.Code.ToLowerInvariant()), Ct);
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await again.Content.ReadAsStringAsync(Ct)).ShouldContain("ticket.already_scanned");

        var second = booking.Passengers.Single(passenger => passenger.SeatNumber == "2");
        (await driver.PostAsync($"/api/booking/fleet/passengers/{second.Id}/no-show", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var cash = await driver.PostAsync($"/api/booking/fleet/bookings/{booking.Id}/cash-collected", null, Ct);
        cash.StatusCode.ShouldBe(HttpStatusCode.OK, await cash.Content.ReadAsStringAsync(Ct));

        var after = (await cash.Content.ReadFromJsonAsync<TripManifest>(Ct))!;
        after.Boarded.ShouldBe(1);
        after.NoShow.ShouldBe(1);
        after.CashToCollect.ShouldBe(0m);
        (await factory.Events.WaitForAsync<BookingCashCollected>(message => message.BookingId == booking.Id)).Amount.ShouldBe(booking.TotalAmount);

        // A passenger marked as a no-show who turns up late can still board.
        (await driver.PostAsync($"/api/booking/fleet/passengers/{second.Id}/board", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Another_operator_cannot_see_or_scan_a_trip()
    {
        var trip = factory.Trips.AddTrip(seats: 4);
        using var customer = factory.Customer();
        var booking = await BookAsync(customer, trip, PaymentMethod.CashToDriver, "3");
        using var stranger = factory.Driver(Guid.NewGuid());

        (await stranger.GetAsync($"/api/booking/fleet/trips/{trip.TripId}/passengers", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var scan = await stranger.PostAsJsonAsync($"/api/booking/fleet/trips/{trip.TripId}/scan", new ScanTicketRequest(booking.Passengers.Single().Ticket!.Code), Ct);
        scan.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await customer.GetAsync($"/api/booking/fleet/trips/{trip.TripId}/passengers", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_ticket_for_another_trip_is_refused()
    {
        var ownerId = Guid.NewGuid();
        var trip = factory.Trips.AddTrip(seats: 4, ownerId: ownerId);
        var other = factory.Trips.AddTrip(seats: 4, ownerId: ownerId);
        using var customer = factory.Customer();
        var booking = await BookAsync(customer, trip, PaymentMethod.CashToDriver, "1");
        await BookAsync(customer, other, PaymentMethod.CashToDriver, "1");
        using var driver = factory.Driver(ownerId);

        var response = await driver.PostAsJsonAsync($"/api/booking/fleet/trips/{other.TripId}/scan", new ScanTicketRequest(booking.Passengers.Single().Ticket!.Code), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("ticket.wrong_trip");
    }

    [Fact]
    public async Task Starting_and_ending_a_trip_stops_sales_and_completes_the_bookings()
    {
        var trip = factory.Trips.AddTrip(seats: 4);
        using var customer = factory.Customer();
        var booking = await BookAsync(customer, trip, PaymentMethod.CashToDriver, "2");

        await factory.PublishAsync(new TripStarted(trip.TripId, trip.OwnerId, Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, DateTime.UtcNow));
        await factory.WaitUntilAsync(db => db.TripInventory.AnyAsync(item => item.Id == trip.TripId && item.Status == InventoryStatus.Departed, Ct));
        await factory.PublishAsync(new TripCompleted(trip.TripId, trip.OwnerId, null, TripType.Bus, DateTime.UtcNow));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(item => item.Id == booking.Id && item.Status == BookingStatus.Completed, Ct));

        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<BookingDbContext>().TripInventory.SingleAsync(item => item.Id == trip.TripId, Ct)).Status.ShouldBe(InventoryStatus.Completed);
        (await customer.GetAsync($"/api/booking/trips/{trip.TripId}/travelling", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await factory.Customer().GetAsync($"/api/booking/trips/{trip.TripId}/travelling", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_fixed_airport_price_is_booked_in_cash_and_the_driver_does_the_job()
    {
        var rate = factory.Trips.AddTransferRate(PalalyAirport, price: 9500m);
        using var customer = factory.Customer();

        var created = await customer.PostAsJsonAsync("/api/booking/hire-requests", AirportRequest(rate.Id), Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var request = (await created.Content.ReadFromJsonAsync<HireRequestResponse>(Ct))!;
        request.Status.ShouldBe(HireRequestStatus.Quoted);
        var quote = request.Quotes.Single();
        quote.IsFixedPrice.ShouldBeTrue();
        quote.Price.ShouldBe(9500m);
        quote.OperatorName.ShouldBe("Palaly Cabs");

        var accepted = await customer.PostAsJsonAsync($"/api/booking/hire-requests/{request.Id}/quotes/{quote.Id}/accept", new AcceptQuoteRequest(PaymentMethod.CashToDriver), Ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created, await accepted.Content.ReadAsStringAsync(Ct));
        var booking = (await accepted.Content.ReadFromJsonAsync<BookingResponse>(Ct))!;
        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.TotalAmount.ShouldBe(9500m);
        booking.TripId.ShouldBe(quote.Id);
        booking.Passengers.Single().Ticket.ShouldNotBeNull();

        using var driver = factory.Driver(rate.OwnerId);
        var jobs = await driver.GetFromJsonAsync<List<HireJob>>("/api/booking/fleet/hire-jobs", Ct);
        var job = jobs!.Single(item => item.BookingId == booking.Id);
        job.ContactPhone.ShouldBe("+94771112230");
        job.FlightNumber.ShouldBe("UL122");
        job.CashDue.ShouldBe(9500m);

        // Pickup is 3 days away: too early to start.
        var early = await driver.PostAsync($"/api/booking/fleet/hire-jobs/{booking.Id}/start", null, Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await early.Content.ReadAsStringAsync(Ct)).ShouldContain("hire.too_early");

        var manifest = await driver.GetFromJsonAsync<TripManifest>($"/api/booking/fleet/trips/{booking.TripId}/passengers", Ct);
        manifest!.Items.Single().PickupAddress.ShouldBe("12 Temple Road, Jaffna");
    }

    [Fact]
    public async Task Owners_quote_and_the_customer_accepts_one_to_pay_by_card()
    {
        using var customer = factory.Customer();
        var created = await customer.PostAsJsonAsync("/api/booking/hire-requests", PrivateRequest(), Ct);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var request = (await created.Content.ReadFromJsonAsync<HireRequestResponse>(Ct))!;
        request.Status.ShouldBe(HireRequestStatus.Open);

        var cheapOwner = Guid.NewGuid();
        var dearOwner = Guid.NewGuid();
        var cheapVan = factory.Trips.AddFleet(cheapOwner).Vehicles.Single();
        var dearVan = factory.Trips.AddFleet(dearOwner).Vehicles.Single();
        using var cheap = factory.Owner(cheapOwner);
        using var dear = factory.Owner(dearOwner);

        var open = await cheap.GetFromJsonAsync<List<OpenHireRequest>>("/api/booking/fleet/hire-requests", Ct);
        open!.ShouldContain(item => item.Id == request.Id);

        var cheapQuote = await QuoteAsync(cheap, request.Id, cheapVan.VehicleId, 18000m);
        await QuoteAsync(dear, request.Id, dearVan.VehicleId, 24000m);
        var twice = await cheap.PostAsJsonAsync($"/api/booking/fleet/hire-requests/{request.Id}/quotes", new SendQuoteRequest(cheapVan.VehicleId, 17000m, null, 12), Ct);
        twice.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var notMine = await cheap.PostAsJsonAsync($"/api/booking/fleet/hire-requests/{request.Id}/quotes", new SendQuoteRequest(dearVan.VehicleId, 17000m, null, 12), Ct);
        (await notMine.Content.ReadAsStringAsync(Ct)).ShouldContain("hire.vehicle");

        var mine = await customer.GetFromJsonAsync<HireRequestResponse>($"/api/booking/hire-requests/{request.Id}", Ct);
        mine!.Quotes.Select(quote => quote.Price).ShouldBe([18000m, 24000m]);
        mine.Quotes[0].VehicleDescription!.ShouldContain("14 seats");

        var accepted = await customer.PostAsJsonAsync($"/api/booking/hire-requests/{request.Id}/quotes/{cheapQuote.Id}/accept", new AcceptQuoteRequest(PaymentMethod.PayHere), Ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created, await accepted.Content.ReadAsStringAsync(Ct));
        var booking = (await accepted.Content.ReadFromJsonAsync<BookingResponse>(Ct))!;
        booking.Status.ShouldBe(BookingStatus.Pending);
        var created2 = await factory.Events.WaitForAsync<BookingCreated>(message => message.BookingId == booking.Id);
        created2.OwnerId.ShouldBe(cheapOwner);
        created2.TotalAmount.ShouldBe(18000m);
        created2.TripType.ShouldBe(TripType.PrivateHire);

        var after = await customer.GetFromJsonAsync<HireRequestResponse>($"/api/booking/hire-requests/{request.Id}", Ct);
        after!.Status.ShouldBe(HireRequestStatus.Accepted);
        after.BookingId.ShouldBe(booking.Id);
        after.Quotes.Single(quote => quote.OwnerId == dearOwner).Status.ShouldBe(QuoteStatus.Declined);
        (await dear.GetFromJsonAsync<List<OpenHireRequest>>("/api/booking/fleet/hire-requests", Ct))!.ShouldNotContain(item => item.Id == request.Id);
    }

    [Fact]
    public async Task A_withdrawn_quote_reopens_the_request_and_customers_can_cancel_it()
    {
        using var customer = factory.Customer();
        var request = (await (await customer.PostAsJsonAsync("/api/booking/hire-requests", PrivateRequest(), Ct)).Content.ReadFromJsonAsync<HireRequestResponse>(Ct))!;
        var ownerId = Guid.NewGuid();
        var van = factory.Trips.AddFleet(ownerId).Vehicles.Single();
        using var owner = factory.Owner(ownerId);
        var quote = await QuoteAsync(owner, request.Id, van.VehicleId, 20000m);

        (await owner.PostAsync($"/api/booking/fleet/quotes/{quote.Id}/withdraw", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await customer.GetFromJsonAsync<HireRequestResponse>($"/api/booking/hire-requests/{request.Id}", Ct))!.Status.ShouldBe(HireRequestStatus.Open);

        var cancelled = await customer.PostAsync($"/api/booking/hire-requests/{request.Id}/cancel", null, Ct);
        (await cancelled.Content.ReadFromJsonAsync<HireRequestResponse>(Ct))!.Status.ShouldBe(HireRequestStatus.Cancelled);
        var list = await customer.GetFromJsonAsync<PagedResult<HireRequestResponse>>("/api/booking/hire-requests", Ct);
        list!.Items.ShouldContain(item => item.Id == request.Id);
        (await factory.Customer().GetAsync($"/api/booking/hire-requests/{request.Id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_request_needs_two_hours_notice_and_a_driver_cannot_quote()
    {
        using var customer = factory.Customer();
        var tooSoon = await customer.PostAsJsonAsync("/api/booking/hire-requests", PrivateRequest() with { PickupAtUtc = DateTime.UtcNow.AddMinutes(90) }, Ct);
        tooSoon.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await tooSoon.Content.ReadAsStringAsync(Ct)).ShouldContain("hire.too_soon");

        using var driver = factory.Driver(Guid.NewGuid());
        (await driver.GetAsync("/api/booking/fleet/hire-requests", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static CreateHireRequest PrivateRequest() => new(
        TripType.PrivateHire, TransferDirection.None, null, null,
        "45 Main Street, Vavuniya", null, null, "Kandy Temple of the Tooth", null,
        DateTime.UtcNow.AddDays(4), 6, 4, VehicleType.Van, true, "Anu Selvan", "0771112230", "Two child seats please");

    private static CreateHireRequest AirportRequest(Guid rateId) => new(
        TripType.AirportTransfer, TransferDirection.FromAirport, PalalyAirport, rateId,
        "12 Temple Road, Jaffna", 9.66m, 80.02m, "Jaffna town", "ul 122",
        DateTime.UtcNow.AddDays(3), 3, 3, VehicleType.Van, true, "Anu Selvan", "0771112230", null);

    private static async Task<HireQuoteResponse> QuoteAsync(HttpClient owner, Guid requestId, Guid vehicleId, decimal price)
    {
        var response = await owner.PostAsJsonAsync($"/api/booking/fleet/hire-requests/{requestId}/quotes", new SendQuoteRequest(vehicleId, price, "AC van, driver speaks Tamil", 12), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<HireQuoteResponse>(Ct))!;
    }

    private static async Task<BookingResponse> BookAsync(HttpClient customer, TripSegmentQuote trip, PaymentMethod method, params string[] seats)
    {
        var hold = await customer.PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(trip.TripId, null, null, seats, null), Ct);
        hold.StatusCode.ShouldBe(HttpStatusCode.OK, await hold.Content.ReadAsStringAsync(Ct));
        var held = (await hold.Content.ReadFromJsonAsync<HoldResponse>(Ct))!;
        var request = new CreateBookingRequest(
            held.HoldId,
            held.SeatNumbers.Select((seat, index) => new PassengerRequest($"Passenger {index + 1}", $"077111224{index}", PassengerGender.Female, seat, null)).ToList(),
            new ContactRequest("Anu Selvan", "0771112230", null, false),
            method,
            null,
            null,
            null);
        var response = await customer.PostAsJsonAsync("/api/booking/bookings", request, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<BookingResponse>(Ct))!;
    }
}
