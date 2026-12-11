using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Notification.Domain;
using Payani.Reporting.Domain;
using Payani.Tracking.Domain;

namespace Payani.Services.Domain.Tests;

public sealed class NotificationTemplateTests
{
    [Fact]
    public void Placeholders_are_filled_and_unknown_ones_left_empty()
    {
        var text = NotificationTemplate.Render(
            "{{code}} உங்கள் Payani குறியீடு. {{ minutes }} நிமிடங்கள். {{unknown}}",
            new Dictionary<string, string> { ["code"] = "482913", ["minutes"] = "5" });

        text.ShouldBe("482913 உங்கள் Payani குறியீடு. 5 நிமிடங்கள். ");
    }

    [Fact]
    public void Campaign_text_follows_the_language()
    {
        var campaign = new Campaign("Pongal", NotificationChannel.Push, CampaignAudience.AllCustomers, null,
            new LocalizedText("Happy Pongal", "இனிய பொங்கல்", "සුබ තෛපොංගල්"),
            new LocalizedText("10% off", "10% தள்ளுபடி", "10% වට්ටම්"), null);

        campaign.TextFor(Language.Tamil).Title.ShouldBe("இனிய பொங்கல்");
        campaign.TextFor(Language.Sinhala).Body.ShouldBe("10% වට්ටම්");
        campaign.Status.ShouldBe(CampaignStatus.Draft);
    }

    [Fact]
    public void A_route_campaign_needs_a_route()
    {
        Should.Throw<DomainException>(() => new Campaign("x", NotificationChannel.Sms, CampaignAudience.CustomersOfRoute, null,
            new LocalizedText("a", "b", "c"), new LocalizedText("a", "b", "c"), null));
    }
}

public sealed class TrackingTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 16, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Positions_are_accepted_only_while_running_and_in_order()
    {
        var tracking = new TripTracking(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Now);
        Should.Throw<DomainException>(() => tracking.RecordPosition(9.66m, 80.02m, 0, 0, Now));

        tracking.Start(Guid.NewGuid(), Now);
        tracking.RecordPosition(9.661500m, 80.025500m, 42m, 180m, Now.AddSeconds(10));
        tracking.RecordPosition(9.600000m, 80.000000m, 40m, 180m, Now.AddSeconds(5));

        tracking.LastLatitude.ShouldBe(9.661500m);
        Should.Throw<DomainException>(() => tracking.RecordPosition(91m, 80m, null, null, Now.AddSeconds(20)));
        tracking.Complete(Now.AddHours(9));
        tracking.Status.ShouldBe(TrackingStatus.Completed);
    }
}

public sealed class DailySalesTests
{
    [Fact]
    public void Totals_split_online_and_cash_and_count_only_the_commission_kept_on_cancellations()
    {
        var owner = Guid.NewGuid();
        var bookedAt = new DateTime(2026, 12, 8, 3, 0, 0, DateTimeKind.Utc);
        var online = new BookingFact(Guid.NewGuid(), "PY-AAAAAAAA", Guid.NewGuid(), null, owner, TripType.Bus, PaymentMethod.PayHere, new DateOnly(2026, 12, 10), bookedAt, 2, 5000m, 100m, 0m, 500m);
        var cash = new BookingFact(Guid.NewGuid(), "PY-BBBBBBBB", Guid.NewGuid(), null, owner, TripType.Bus, PaymentMethod.CashToDriver, new DateOnly(2026, 12, 10), bookedAt, 1, 2500m, 50m, 0m, 250m);
        var cancelled = new BookingFact(Guid.NewGuid(), "PY-CCCCCCCC", Guid.NewGuid(), null, owner, TripType.Bus, PaymentMethod.PayHere, new DateOnly(2026, 12, 10), bookedAt, 1, 2500m, 50m, 0m, 250m);
        cancelled.MarkCancelled(bookedAt.AddHours(1));
        cancelled.AddRefund(2250m);
        cancelled.SetCommission(25m); // Payment Service returned 90% of the commission with the 90% refund.

        var summary = new DailySalesSummary(online.BookedDate, owner, TripType.Bus);
        summary.Recalculate([online, cash, cancelled], bookedAt);

        online.BookedDate.ShouldBe(new DateOnly(2026, 12, 8));
        summary.Bookings.ShouldBe(2);
        summary.Seats.ShouldBe(3);
        summary.Cancellations.ShouldBe(1);
        summary.Commission.ShouldBe(775m);
        summary.Refunds.ShouldBe(2250m);
        summary.OnlineAmount.ShouldBe(5100m + 2550m);
        summary.CashAmount.ShouldBe(2550m);
        summary.NetToOwner.ShouldBe(10000m - 775m - 2250m);
    }
}
