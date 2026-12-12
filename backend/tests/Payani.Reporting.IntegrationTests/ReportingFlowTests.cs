using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Reporting.Application.Reports;

namespace Payani.Reporting.IntegrationTests;

/// <summary>Each test books on its own past dates, so the tests share one database without seeing each other.</summary>
public sealed class ReportingFlowTests(ReportingApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_dashboard_adds_up_sales_revenue_cancellations_and_top_routes()
    {
        var day = new DateOnly(2026, 10, 5);
        var jaffna = Guid.NewGuid();
        var kandy = Guid.NewGuid();
        var owner = Guid.NewGuid();
        await api.PublishAsync(new TripCreated(Guid.NewGuid(), jaffna, owner, Guid.NewGuid(), TripType.Bus, "Jaffna", "Colombo", DateTime.UtcNow, 40, 3200m, "LKR"));
        await api.WaitUntilAsync(db => db.Routes.AnyAsync(route => route.RouteId == jaffna, Ct));

        // Commission arrives before the booking it belongs to: it is kept until the booking comes.
        var early = Confirmed(day, owner, jaffna, "யாழ்ப்பாணம் → கொழும்பு", seats: 2, fare: 6400m, fee: 200m, discount: 0m);
        await api.PublishAsync(new BookingCommissionChanged(early.BookingId, owner, 640m, "LKR"));
        await api.WaitUntilAsync(db => db.PendingCommissions.AnyAsync(item => item.BookingId == early.BookingId, Ct));
        await PublishConfirmedAsync(early);

        var discounted = Confirmed(day, owner, jaffna, "Jaffna → Colombo", seats: 1, fare: 3200m, fee: 100m, discount: 320m);
        await PublishConfirmedAsync(discounted);
        await api.PublishAsync(new BookingCommissionChanged(discounted.BookingId, owner, 320m, "LKR"));

        var cancelled = Confirmed(day.AddDays(1), owner, kandy, "Kandy → Colombo", seats: 1, fare: 1500m, fee: 100m, discount: 0m);
        await PublishConfirmedAsync(cancelled);
        await api.PublishAsync(new BookingCommissionChanged(cancelled.BookingId, owner, 0m, "LKR") { OccurredAtUtc = At(day.AddDays(2)) });
        await api.PublishAsync(new BookingCancelled(cancelled.BookingId, cancelled.BookingReference, cancelled.TripId, cancelled.PayerUserId, ["5"], "Trip cancelled", 1600m, "LKR") { OccurredAtUtc = At(day.AddDays(2)) });
        await api.PublishAsync(new RefundIssued(Guid.NewGuid(), Guid.NewGuid(), cancelled.BookingId, 1600m, "LKR", "R1"));
        await api.WaitUntilAsync(db => db.BookingFacts.AnyAsync(fact => fact.Id == cancelled.BookingId && fact.IsCancelled && fact.RefundAmount == 1600m, Ct));
        await api.WaitUntilAsync(db => db.BookingFacts.AnyAsync(fact => fact.Id == discounted.BookingId && fact.Commission == 320m, Ct));
        await api.WaitUntilAsync(db => db.DailySales.AnyAsync(row => row.Date == day.AddDays(1) && row.Refunds == 1600m, Ct));

        using var admin = api.Admin();
        var dashboard = await admin.GetFromJsonAsync<DashboardResponse>($"/api/reporting/admin/dashboard?from={day:yyyy-MM-dd}&to={day.AddDays(6):yyyy-MM-dd}", Ct);
        var totals = dashboard!.Totals;
        totals.Bookings.ShouldBe(2);
        totals.Cancellations.ShouldBe(1);
        totals.Seats.ShouldBe(3);
        totals.Sales.ShouldBe(6600m + 2980m + 1600m);
        totals.Commission.ShouldBe(960m);
        totals.Refunds.ShouldBe(1600m);
        // Commission 960 + booking fees kept 300 - discount 320; the cancelled trip's fee was refunded.
        totals.PlatformRevenue.ShouldBe(940m);
        dashboard.Daily.Count.ShouldBe(7);
        dashboard.Daily[0].Bookings.ShouldBe(2);
        dashboard.Daily[1].Cancellations.ShouldBe(1);

        // Top routes leave cancelled bookings out and use the English name from Trip Service.
        var top = dashboard.TopRoutes.ShouldHaveSingleItem();
        top.RouteId.ShouldBe(jaffna);
        top.Name.ShouldBe("Jaffna → Colombo");
        top.Seats.ShouldBe(3);
        dashboard.TopOperators.ShouldHaveSingleItem().Name.ShouldBe("Yarl Express");
    }

    [Fact]
    public async Task Repeated_events_do_not_count_twice_and_the_previous_period_is_compared()
    {
        var day = new DateOnly(2026, 9, 14);
        var owner = Guid.NewGuid();
        var lastWeek = Confirmed(day.AddDays(-7), owner, Guid.NewGuid(), "Vavuniya → Colombo", seats: 1, fare: 2000m, fee: 100m, discount: 0m);
        var thisWeek = Confirmed(day, owner, Guid.NewGuid(), "Vavuniya → Colombo", seats: 1, fare: 2000m, fee: 100m, discount: 0m);
        await PublishConfirmedAsync(lastWeek);
        await PublishConfirmedAsync(thisWeek);
        await api.PublishAsync(thisWeek with { EventId = Guid.NewGuid() });
        await Task.Delay(500, Ct);

        using var admin = api.Admin();
        var dashboard = await admin.GetFromJsonAsync<DashboardResponse>($"/api/reporting/admin/dashboard?from={day:yyyy-MM-dd}&to={day.AddDays(6):yyyy-MM-dd}", Ct);
        dashboard!.Totals.Bookings.ShouldBe(1);
        dashboard.PreviousPeriod.Bookings.ShouldBe(1);
        dashboard.PreviousPeriod.Sales.ShouldBe(2100m);
    }

    [Fact]
    public async Task Commission_published_at_the_same_moment_as_the_booking_is_never_lost()
    {
        // Payment Service publishes BookingCommissionChanged right after BookingConfirmed, so the two are handled in
        // parallel. Each booking must end with its commission and no commission left waiting.
        var day = new DateOnly(2026, 7, 6);
        for (var round = 0; round < 10; round++)
        {
            var booking = Confirmed(day, Guid.NewGuid(), Guid.NewGuid(), "Jaffna → Colombo", seats: 1, fare: 3200m, fee: 100m, discount: 0m);
            await Task.WhenAll(
                api.PublishAsync(booking),
                api.PublishAsync(new BookingCommissionChanged(booking.BookingId, booking.OwnerId, 320m, "LKR")));

            await api.WaitUntilAsync(db => db.BookingFacts.AnyAsync(fact => fact.Id == booking.BookingId && fact.Commission == 320m, Ct));
            using var scope = api.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<Payani.Reporting.Infrastructure.Persistence.ReportingDbContext>();
            (await db.PendingCommissions.AnyAsync(item => item.BookingId == booking.BookingId, Ct)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Finance_exports_the_bookings_as_csv_and_the_range_is_checked()
    {
        var day = new DateOnly(2026, 8, 3);
        var booking = Confirmed(day, Guid.NewGuid(), Guid.NewGuid(), "Point Pedro, Jaffna → Colombo", seats: 1, fare: 3000m, fee: 100m, discount: 0m);
        await PublishConfirmedAsync(booking);

        using var finance = api.Finance();
        var response = await finance.GetAsync($"/api/reporting/admin/bookings.csv?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csv = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(Ct));
        csv.ShouldContain(booking.BookingReference);
        csv.ShouldContain("\"Point Pedro, Jaffna → Colombo\"");
        csv.ShouldContain(",3000.00,100.00,0.00,3100.00,");

        using var operations = api.Admin();
        (await operations.GetAsync($"/api/reporting/admin/bookings.csv?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await operations.GetAsync("/api/reporting/admin/dashboard?from=2026-08-10&to=2026-08-01", Ct)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await operations.GetAsync("/api/reporting/admin/dashboard?from=2024-01-01&to=2026-08-01", Ct)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var customer = api.ClientFor("Customer");
        (await customer.GetAsync("/api/reporting/admin/dashboard", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task PublishConfirmedAsync(BookingConfirmed booking)
    {
        await api.PublishAsync(booking);
        await api.WaitUntilAsync(db => db.BookingFacts.AnyAsync(fact => fact.Id == booking.BookingId, Ct));
    }

    private static DateTime At(DateOnly day) => SriLankaTime.ToUtc(day.ToDateTime(new TimeOnly(10, 0)));

    private static BookingConfirmed Confirmed(DateOnly bookedOn, Guid ownerId, Guid routeId, string routeName, int seats, decimal fare, decimal fee, decimal discount) =>
        new(
            Guid.NewGuid(),
            "PY-" + Convert.ToHexString(Guid.NewGuid().ToByteArray())[..8],
            Guid.NewGuid(),
            ownerId,
            Guid.NewGuid(),
            "Kavitha Raj",
            "+94771234567",
            Enumerable.Range(1, seats).Select(seat => seat.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToList(),
            At(bookedOn.AddDays(3)),
            fare + fee - discount,
            "LKR",
            "ta",
            PaymentMethod.PayHere,
            "Jaffna",
            "Colombo",
            ["T1"],
            null,
            new BookingFigures(TripType.Bus, routeId, routeName, "Yarl Express", seats, fare, fee, discount))
        {
            OccurredAtUtc = At(bookedOn),
        };
}
