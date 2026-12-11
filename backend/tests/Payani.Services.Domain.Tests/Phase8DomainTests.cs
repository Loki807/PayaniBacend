using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Notification.Domain;
using Payani.Payment.Domain;
using Payani.Reporting.Domain;

namespace Payani.Services.Domain.Tests;

public sealed class PayoutDomainTests
{
    private static readonly DateTime Now = new(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void A_payout_totals_lines_by_type_and_nets_them()
    {
        var owner = Guid.NewGuid();
        OwnerLedgerEntry[] entries =
        [
            new(owner, LedgerEntryType.Fare, 10000m, "Fare", Now),
            new(owner, LedgerEntryType.Commission, -1000m, "Commission", Now),
            new(owner, LedgerEntryType.Refund, -2000m, "Refund", Now),
            new(owner, LedgerEntryType.Commission, 200m, "Commission returned", Now),
            new(owner, LedgerEntryType.CashCollected, -3000m, "Cash", Now),
            new(owner, LedgerEntryType.Adjustment, -500m, "Cash not collected", Now),
        ];

        var payout = Payout.FromEntries(owner, new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 8), entries);

        payout.FareAmount.ShouldBe(9500m);
        payout.CommissionAmount.ShouldBe(800m);
        payout.RefundAmount.ShouldBe(2000m);
        payout.CashCollectedAmount.ShouldBe(3000m);
        payout.NetAmount.ShouldBe(entries.Sum(entry => entry.Amount));
        payout.Status.ShouldBe(PayoutStatus.Draft);
    }

    [Fact]
    public void A_payout_is_approved_then_paid_and_cannot_be_cancelled_after()
    {
        var payout = new Payout(Guid.NewGuid(), new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 8), 5000m, 500m, 0m, 0m);
        Should.Throw<DomainException>(() => payout.MarkPaid("REF", Now));
        Should.Throw<DomainException>(() => payout.MarkFailed("Bank said no"));

        payout.Approve(Guid.NewGuid(), Now);
        payout.MarkPaid("BOC-1", Now);
        var line = payout.ToLedgerEntry(Now);

        line.Amount.ShouldBe(-4500m);
        line.EntryType.ShouldBe(LedgerEntryType.Payout);
        line.PayoutId.ShouldBe(payout.Id);
        Should.Throw<DomainException>(() => payout.Cancel("Too late"));
    }

    [Fact]
    public void Weeks_start_on_monday_in_sri_lanka()
    {
        Payani.Payment.Application.Payouts.PayoutService.WeekStart(new DateOnly(2026, 11, 8)).ShouldBe(new DateOnly(2026, 11, 2));
        Payani.Payment.Application.Payouts.PayoutService.WeekStart(new DateOnly(2026, 11, 2)).ShouldBe(new DateOnly(2026, 11, 2));

        // Monday 00:30 in Colombo is still Sunday in UTC: last week is the one before.
        Payani.Payment.Application.Payouts.PayoutService.LastWeekStart(new DateTime(2026, 11, 8, 19, 0, 0, DateTimeKind.Utc)).ShouldBe(new DateOnly(2026, 11, 2));
    }
}

public sealed class ReportingFactTests
{
    private static readonly DateTime Booked = new(2026, 10, 5, 4, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Platform_revenue_is_commission_and_fee_less_discount()
    {
        var fact = Fact(fare: 6400m, fee: 200m, discount: 300m, commission: 640m);
        fact.PlatformRevenue.ShouldBe(540m);
    }

    [Fact]
    public void A_full_refund_gives_back_the_fee_but_a_partial_one_keeps_it()
    {
        var partial = Fact(fare: 3000m, fee: 100m, discount: 0m, commission: 300m);
        partial.MarkCancelled(Booked);
        partial.SetCommission(150m);
        partial.AddRefund(1500m);
        partial.PlatformRevenue.ShouldBe(250m);

        var full = Fact(fare: 3000m, fee: 100m, discount: 0m, commission: 300m);
        full.MarkCancelled(Booked);
        full.SetCommission(0m);
        full.AddRefund(3100m);
        full.PlatformRevenue.ShouldBe(0m);
    }

    [Fact]
    public void The_daily_row_counts_cancellations_and_keeps_their_refunds()
    {
        var kept = Fact(fare: 2000m, fee: 100m, discount: 0m, commission: 200m);
        var cancelled = Fact(fare: 1000m, fee: 100m, discount: 0m, commission: 0m);
        cancelled.MarkCancelled(Booked);
        cancelled.AddRefund(1100m);
        var row = new DailySalesSummary(kept.BookedDate, kept.OwnerId, TripType.Bus);

        row.Recalculate([kept, cancelled], Booked);

        row.Bookings.ShouldBe(1);
        row.Cancellations.ShouldBe(1);
        row.GrossFare.ShouldBe(3000m);
        row.Refunds.ShouldBe(1100m);
        row.Commission.ShouldBe(200m);
        row.PlatformRevenue.ShouldBe(300m);
        row.Date.ShouldBe(new DateOnly(2026, 10, 5));
    }

    private static BookingFact Fact(decimal fare, decimal fee, decimal discount, decimal commission) =>
        new(Guid.NewGuid(), "PY-ABCD1234", Guid.NewGuid(), Guid.NewGuid(), Guid.Parse("10000000-0000-4000-8000-000000000020"), TripType.Bus, PaymentMethod.PayHere,
            new DateOnly(2026, 10, 8), Booked, 2, fare, fee, discount, commission, "Jaffna → Colombo", "Yarl Express");
}

public sealed class CampaignDomainTests
{
    [Fact]
    public void A_route_campaign_needs_a_route_and_only_drafts_change()
    {
        var text = new LocalizedText("Hello", "வணக்கம்", "ආයුබෝවන්");
        Should.Throw<DomainException>(() => new Campaign("No route", NotificationChannel.Sms, CampaignAudience.CustomersOfRoute, null, text, text, null));

        var campaign = new Campaign("Everyone", NotificationChannel.Push, CampaignAudience.AllCustomers, Guid.NewGuid(), text, text, null);
        campaign.RouteId.ShouldBeNull();
        campaign.Schedule(DateTime.UtcNow.AddMinutes(-1));
        campaign.IsDue(DateTime.UtcNow).ShouldBeTrue();
        campaign.StartSending(3);

        Should.Throw<DomainException>(() => campaign.Update("Changed", CampaignAudience.AllOwners, null, text, text));
        Should.Throw<DomainException>(() => campaign.Cancel());
        campaign.RecordResult(2, 1, DateTime.UtcNow);
        campaign.Status.ShouldBe(CampaignStatus.Sent);
    }
}
