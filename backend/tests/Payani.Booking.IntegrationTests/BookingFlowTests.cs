using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Payani.Booking.Application.Abstractions;
using Payani.Booking.Application.Admin;
using Payani.Booking.Application.Bookings;
using Payani.Booking.Application.Common;
using Payani.Booking.Application.Holds;
using Payani.Booking.Application.Saga;
using Payani.Booking.Domain;
using Payani.Booking.Infrastructure.Persistence;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Contracts.Trips;

namespace Payani.Booking.IntegrationTests;

/// <summary>Runs one test at a time with the other booking test classes: they share the payment settings row.</summary>
[Collection(BookingCollection.Name)]
public sealed class BookingFlowTests(BookingApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Seat_map_is_public_and_shows_held_and_booked_seats()
    {
        var trip = factory.Trips.AddTrip(seats: 6);
        using var customer = factory.Customer();
        await HoldAsync(customer, trip, "2");

        var map = await factory.Anonymous().GetFromJsonAsync<SeatMapResponse>($"/api/booking/trips/{trip.TripId}/seats", Ct);

        map!.TotalSeats.ShouldBe(6);
        map.Seats.Single(seat => seat.SeatNumber == "2").Status.ShouldBe(SeatStatus.Held);
        map.AvailableSeats.ShouldBe(5);
    }

    [Fact]
    public async Task Only_one_of_many_customers_racing_for_a_seat_gets_it()
    {
        var trip = factory.Trips.AddTrip();
        var attempts = Enumerable.Range(0, 12).Select(async _ =>
        {
            using var customer = factory.Customer();
            return (await customer.PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(trip.TripId, null, null, ["7"], null), Ct)).StatusCode;
        });

        var results = await Task.WhenAll(attempts);

        results.Count(status => status == HttpStatusCode.OK).ShouldBe(1);
        results.Count(status => status == HttpStatusCode.Conflict).ShouldBe(11);
    }

    [Fact]
    public async Task A_seat_count_takes_the_next_free_seats()
    {
        var trip = factory.Trips.AddTrip(seats: 4);
        using var first = factory.Customer();
        using var second = factory.Customer();
        await HoldAsync(first, trip, "1");

        var response = await second.PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(trip.TripId, null, null, null, 2), Ct);
        var hold = await response.Content.ReadFromJsonAsync<HoldResponse>(Ct);

        hold!.SeatNumbers.ShouldBe(["2", "3"]);
        hold.Price.Total.ShouldBe(2 * (3200m + 50m));
    }

    [Fact]
    public async Task Card_booking_waits_for_payment_then_confirms_with_tickets()
    {
        var trip = factory.Trips.AddTrip();
        var userId = Guid.NewGuid();
        using var customer = factory.Customer(userId);
        var hold = await HoldAsync(customer, trip, "3", "4");

        var created = await CreateAsync(customer, hold, PaymentMethod.PayHere, trip.From.Points[0].Id);
        created.Status.ShouldBe(BookingStatus.Pending);
        created.PickupPointName.ShouldBe("Pettah bus stand");
        created.TotalAmount.ShouldBe(6500m);
        var createdEvent = await factory.Events.WaitForAsync<BookingCreated>(message => message.BookingId == created.Id);
        createdEvent.SeatSubtotal.ShouldBe(6400m);
        createdEvent.ContactPhone.ShouldBe("+94771112230");

        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), created.Id, 6500m, "LKR", "payhere", "320012345"));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(booking => booking.Id == created.Id && booking.Status == BookingStatus.Confirmed, Ct));

        var booking = await customer.GetFromJsonAsync<BookingResponse>($"/api/booking/bookings/{created.Id}", Ct);
        booking!.PaymentState.ShouldBe(PaymentState.Paid);
        booking.Passengers.ShouldAllBe(passenger => passenger.Ticket != null && !passenger.Ticket.IsVoid);
        var confirmed = await factory.Events.WaitForAsync<BookingConfirmed>(message => message.BookingId == created.Id);
        confirmed.TicketCodes.Count.ShouldBe(2);
        confirmed.FromStopName.ShouldBe("Colombo");

        // Reporting gets the money split and the route.
        var figures = confirmed.Figures.ShouldNotBeNull();
        figures.RouteId.ShouldBe(trip.RouteId);
        figures.PassengerCount.ShouldBe(2);
        figures.SeatSubtotal.ShouldBe(6400m);
        figures.BookingFee.ShouldBe(100m);
    }

    [Fact]
    public async Task Booking_needs_a_live_hold_of_the_same_customer()
    {
        var trip = factory.Trips.AddTrip();
        using var owner = factory.Customer();
        using var stranger = factory.Customer();
        var hold = await HoldAsync(owner, trip, "5");

        var response = await stranger.PostAsJsonAsync("/api/booking/bookings", Request(hold, PaymentMethod.PayHere), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ladies_only_seats_need_a_female_passenger()
    {
        var trip = factory.Trips.AddTrip(ladiesOnly: ["1"]);
        using var customer = factory.Customer();
        var hold = await HoldAsync(customer, trip, "1");
        var request = Request(hold, PaymentMethod.PayHere) with
        {
            Passengers = [new PassengerRequest("Siva Kumar", "0771112231", PassengerGender.Male, "1", null)],
        };

        var response = await customer.PostAsJsonAsync("/api/booking/bookings", request, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("booking.ladies_only");
    }

    [Fact]
    public async Task Cash_booking_is_confirmed_at_once_and_follows_the_admin_switch()
    {
        var trip = factory.Trips.AddTrip();
        using var customer = factory.Customer();
        var hold = await HoldAsync(customer, trip, "8");

        var booking = await CreateAsync(customer, hold, PaymentMethod.CashToDriver);

        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.PaymentState.ShouldBe(PaymentState.CashDue);
        booking.Passengers.Single().Ticket.ShouldNotBeNull();

        try
        {
            await factory.PublishAsync(new PaymentSettingsChanged(false, true, 25000m) { OccurredAtUtc = DateTime.UtcNow.AddYears(1) });
            await factory.WaitUntilAsync(db => db.Settings.AnyAsync(settings => !settings.CashEnabled, Ct));
            var second = await HoldAsync(customer, trip, "9");

            var refused = await customer.PostAsJsonAsync("/api/booking/bookings", Request(second, PaymentMethod.CashToDriver), Ct);

            refused.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
            (await refused.Content.ReadAsStringAsync(Ct)).ShouldContain("booking.payment_method");
        }
        finally
        {
            await factory.PublishAsync(new PaymentSettingsChanged(true, true, 25000m) { OccurredAtUtc = DateTime.UtcNow.AddYears(2) });
            await factory.WaitUntilAsync(db => db.Settings.AnyAsync(settings => settings.CashEnabled, Ct));
        }
    }

    [Fact]
    public async Task Finance_records_cash_collection()
    {
        var trip = factory.Trips.AddTrip();
        using var customer = factory.Customer();
        var booking = await CreateAsync(customer, await HoldAsync(customer, trip, "10"), PaymentMethod.CashToDriver);
        using var finance = factory.Finance();

        var response = await finance.PostAsync($"/api/booking/admin/bookings/{booking.Id}/cash-collected", null, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<BookingResponse>(Ct))!.PaymentState.ShouldBe(PaymentState.CashCollected);
        (await factory.Events.WaitForAsync<BookingCashCollected>(message => message.BookingId == booking.Id)).Amount.ShouldBe(3250m);
    }

    [Fact]
    public async Task A_booked_seat_stays_taken_even_if_redis_forgets_the_hold()
    {
        var trip = factory.Trips.AddTrip();
        using var first = factory.Customer();
        var hold = await HoldAsync(first, trip, "11");
        await CreateAsync(first, hold, PaymentMethod.PayHere);
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<ISeatHoldStore>().ReleaseAsync(hold.HoldId, Ct);
        }

        using var second = factory.Customer();
        var response = await second.PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(trip.TripId, null, null, ["11"], null), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Unpaid_bookings_expire_and_free_their_seats()
    {
        var trip = factory.Trips.AddTrip();
        using var customer = factory.Customer();
        var booking = await CreateAsync(customer, await HoldAsync(customer, trip, "12"), PaymentMethod.PayHere);

        using (var scope = factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var later = new FixedTimeProvider(DateTimeOffset.UtcNow.AddMinutes(30));
            var saga = new BookingSaga(
                services.GetRequiredService<IBookingDbContext>(),
                services.GetRequiredService<BookingLifecycle>(),
                services.GetRequiredService<ISeatHoldStore>(),
                services.GetRequiredService<IOptions<BookingOptions>>(),
                later,
                NullLogger<BookingSaga>.Instance);
            (await saga.ExpireOverdueAsync(Ct)).ShouldBeGreaterThanOrEqualTo(1);
        }

        var expired = await customer.GetFromJsonAsync<BookingResponse>($"/api/booking/bookings/{booking.Id}", Ct);
        expired!.Status.ShouldBe(BookingStatus.Expired);
        (await factory.Events.WaitForAsync<BookingCancelled>(message => message.BookingId == booking.Id)).RefundAmount.ShouldBe(0m);
        var map = await factory.Anonymous().GetFromJsonAsync<SeatMapResponse>($"/api/booking/trips/{trip.TripId}/seats", Ct);
        map!.Seats.Single(seat => seat.SeatNumber == "12").Status.ShouldBe(SeatStatus.Available);

        // PayHere's notification arrives after all: the money goes straight back.
        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), booking.Id, 3250m, "LKR", "payhere", "320099999"));
        var refund = await factory.Events.WaitForAsync<BookingCancelled>(message => message.BookingId == booking.Id && message.RefundAmount > 0);
        refund.RefundAmount.ShouldBe(3250m);
    }

    [Fact]
    public async Task Customer_cancellation_refunds_by_the_policy()
    {
        var trip = factory.Trips.AddTrip(departureUtc: DateTime.UtcNow.AddHours(10));
        using var customer = factory.Customer();
        var booking = await CreateAsync(customer, await HoldAsync(customer, trip, "1"), PaymentMethod.PayHere);
        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), booking.Id, 3250m, "LKR", "payhere", "320011111"));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(item => item.Id == booking.Id && item.Status == BookingStatus.Confirmed, Ct));

        var quote = await customer.GetFromJsonAsync<CancellationQuote>($"/api/booking/bookings/{booking.Id}/cancellation-quote", Ct);
        quote!.RefundAmount.ShouldBe(1600m);

        var response = await customer.PostAsJsonAsync($"/api/booking/bookings/{booking.Id}/cancel", new CancelBookingRequest("Plans changed"), Ct);
        var cancelled = await response.Content.ReadFromJsonAsync<BookingResponse>(Ct);

        cancelled!.Status.ShouldBe(BookingStatus.Cancelled);
        cancelled.RefundAmount.ShouldBe(1600m);
        cancelled.Passengers.ShouldAllBe(passenger => passenger.Ticket!.IsVoid);
        (await factory.Events.WaitForAsync<BookingCancelled>(message => message.BookingId == booking.Id)).RefundAmount.ShouldBe(1600m);
    }

    [Fact]
    public async Task Trip_cancellation_cancels_every_booking_with_a_full_refund()
    {
        var trip = factory.Trips.AddTrip();
        using var customer = factory.Customer();
        var paid = await CreateAsync(customer, await HoldAsync(customer, trip, "2"), PaymentMethod.PayHere);
        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), paid.Id, 3250m, "LKR", "payhere", "320022222"));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(item => item.Id == paid.Id && item.Status == BookingStatus.Confirmed, Ct));
        var cash = await CreateAsync(customer, await HoldAsync(customer, trip, "3"), PaymentMethod.CashToDriver);

        await factory.PublishAsync(new TripCancelled(trip.TripId, trip.OwnerId, "Bus breakdown", Guid.NewGuid()));
        await factory.WaitUntilAsync(db => db.Bookings.CountAsync(item => item.TripId == trip.TripId && item.Status == BookingStatus.Cancelled, Ct).ContinueWith(task => task.Result == 2, TaskScheduler.Default));

        (await factory.Events.WaitForAsync<BookingCancelled>(message => message.BookingId == paid.Id)).RefundAmount.ShouldBe(3250m);
        (await factory.Events.WaitForAsync<BookingCancelled>(message => message.BookingId == cash.Id)).RefundAmount.ShouldBe(0m);
        using var scope = factory.Services.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<BookingDbContext>().TripInventory.SingleAsync(item => item.Id == trip.TripId, Ct)).Status.ShouldBe(InventoryStatus.Cancelled);
    }

    [Fact]
    public async Task Admin_can_find_and_cancel_a_booking_with_a_full_refund()
    {
        var trip = factory.Trips.AddTrip(departureUtc: DateTime.UtcNow.AddHours(3));
        using var customer = factory.Customer();
        var booking = await CreateAsync(customer, await HoldAsync(customer, trip, "4"), PaymentMethod.PayHere);
        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), booking.Id, 3250m, "LKR", "payhere", "320033333"));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(item => item.Id == booking.Id && item.Status == BookingStatus.Confirmed, Ct));
        using var operations = factory.Operations();

        var found = await operations.GetFromJsonAsync<PagedResult<AdminBookingListItem>>($"/api/booking/admin/bookings?search={booking.Reference}", Ct);
        found!.Items.Single().Id.ShouldBe(booking.Id);
        var response = await operations.PostAsJsonAsync($"/api/booking/admin/bookings/{booking.Id}/cancel", new AdminCancelRequest("Customer called the hotline", FullRefund: true), Ct);

        (await response.Content.ReadFromJsonAsync<BookingResponse>(Ct))!.RefundAmount.ShouldBe(3250m);
    }

    [Fact]
    public async Task Customers_cannot_use_admin_endpoints()
    {
        using var customer = factory.Customer();

        (await customer.GetAsync("/api/booking/admin/bookings", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await factory.Anonymous().PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(Guid.NewGuid(), null, null, ["1"], null), Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_trip_can_be_rated_once_after_travelling()
    {
        var trip = factory.Trips.AddTrip();
        var userId = Guid.NewGuid();
        using var customer = factory.Customer(userId);
        var booking = await CreateAsync(customer, await HoldAsync(customer, trip, "9"), PaymentMethod.PayHere);
        await factory.PublishAsync(new PaymentSucceeded(Guid.NewGuid(), booking.Id, booking.TotalAmount, "LKR", "payhere", "320077777"));
        await factory.WaitUntilAsync(db => db.Bookings.AnyAsync(item => item.Id == booking.Id && item.Status == BookingStatus.Confirmed, Ct));

        var early = await customer.PostAsJsonAsync($"/api/booking/bookings/{booking.Id}/review", new ReviewRequest(5, "Great"), Ct);
        early.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await customer.GetFromJsonAsync<BookingResponse>($"/api/booking/bookings/{booking.Id}", Ct))!.CanReview.ShouldBeFalse();

        using (var scope = factory.Services.CreateScope())
        {
            var services = scope.ServiceProvider;
            var afterArrival = new ReviewService(
                services.GetRequiredService<IBookingDbContext>(),
                new FixedTimeProvider(new DateTimeOffset(trip.ArrivalUtc.AddHours(1), TimeSpan.Zero)),
                services.GetRequiredService<FluentValidation.IValidator<ReviewRequest>>());

            (await afterArrival.AddAsync(booking.Id, Guid.NewGuid(), new ReviewRequest(5, null), Ct)).Error.ShouldBe(BookingErrors.BookingNotFound);
            (await afterArrival.AddAsync(booking.Id, userId, new ReviewRequest(0, null), Ct)).IsFailure.ShouldBeTrue();
            var added = await afterArrival.AddAsync(booking.Id, userId, new ReviewRequest(4, "  Clean bus, on time  "), Ct);
            added.Value.Rating.ShouldBe(4);
            added.Value.Comment.ShouldBe("Clean bus, on time");
            (await afterArrival.AddAsync(booking.Id, userId, new ReviewRequest(1, null), Ct)).Error.ShouldBe(BookingErrors.AlreadyReviewed);
        }

        var reviewed = await customer.GetFromJsonAsync<BookingResponse>($"/api/booking/bookings/{booking.Id}", Ct);
        reviewed!.Review!.Rating.ShouldBe(4);
        reviewed.CanReview.ShouldBeFalse();
        (await customer.PostAsJsonAsync($"/api/booking/bookings/{booking.Id}/review", new ReviewRequest(5, null), Ct)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Anyone_can_see_which_payment_methods_are_on()
    {
        var options = await factory.Anonymous().GetFromJsonAsync<PaymentOptionsResponse>("/api/booking/payment-options", Ct);

        options!.Currency.ShouldBe("LKR");
        options.CashLimitPerBooking.ShouldBeGreaterThanOrEqualTo(0m);
    }

    private static async Task<HoldResponse> HoldAsync(HttpClient client, TripSegmentQuote trip, params string[] seats)
    {
        var response = await client.PostAsJsonAsync("/api/booking/holds", new CreateHoldRequest(trip.TripId, null, null, seats, null), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<HoldResponse>(Ct))!;
    }

    private static async Task<BookingResponse> CreateAsync(HttpClient client, HoldResponse hold, PaymentMethod method, Guid? pickupPointId = null)
    {
        var response = await client.PostAsJsonAsync("/api/booking/bookings", Request(hold, method) with { PickupPointId = pickupPointId }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<BookingResponse>(Ct))!;
    }

    private static CreateBookingRequest Request(HoldResponse hold, PaymentMethod method) =>
        new(
            hold.HoldId,
            hold.SeatNumbers.Select((seat, index) => new PassengerRequest(index == 0 ? "Anu Selvan" : $"Passenger {index + 1}", index == 0 ? "0771112230" : $"077111223{index}", PassengerGender.Female, seat, null)).ToList(),
            new ContactRequest("Anu Selvan", "0771112230", "anu@example.com", false),
            method,
            null,
            null,
            null);
}
