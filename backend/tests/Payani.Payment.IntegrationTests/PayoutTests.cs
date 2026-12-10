using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Payouts;
using Payani.Payment.Domain;
using Payani.Payment.Infrastructure.Persistence;
using Payani.ServiceDefaults.Security;
using Payani.BuildingBlocks.Contracts.Security;

namespace Payani.Payment.IntegrationTests;

/// <summary>
/// Weekly settlement. Every test works on the week of Monday 2 November 2026 with its own owners, so tests can run in
/// any order: a second run for the same week only adds payouts for owners that have none yet.
/// </summary>
public sealed class PayoutTests(PaymentApiFactory factory)
{
    private static readonly DateOnly Week = new(2026, 11, 2);
    private static readonly DateTime MidWeekUtc = SriLankaTime.ToUtc(new DateTime(2026, 11, 4, 9, 0, 0));
    private static readonly DateTime AfterWeekUtc = SriLankaTime.ToUtc(new DateTime(2026, 11, 10, 9, 0, 0));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_week_is_settled_for_trips_that_have_run_and_finance_pays_it()
    {
        var ownerId = Guid.NewGuid();
        await PayeeAsync(ownerId, withBank: true);
        await SeedBookingAsync(ownerId, fare: 10000m, commission: 1000m, departureUtc: MidWeekUtc);
        await SeedBookingAsync(ownerId, fare: 4000m, commission: 400m, departureUtc: MidWeekUtc, cashCollected: 4100m);
        var notYetRun = await SeedBookingAsync(ownerId, fare: 3000m, commission: 300m, departureUtc: AfterWeekUtc);

        using var finance = factory.Finance();
        var run = await GenerateAsync(finance);
        run.PeriodEnd.ShouldBe(new DateOnly(2026, 11, 8));

        var payout = await PayoutOfAsync(finance, ownerId);
        payout.Fares.ShouldBe(14000m);
        payout.Commission.ShouldBe(1400m);
        payout.CashCollected.ShouldBe(4100m);
        payout.NetAmount.ShouldBe(8500m);
        payout.Status.ShouldBe(PayoutStatus.Draft);
        payout.OwnerName.ShouldBe("Owner " + ownerId.ToString()[..4]);

        // The trip after the week stays open for the next settlement.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
            (await db.Ledger.Where(entry => entry.BookingId == notYetRun).AllAsync(entry => entry.PayoutId == null, Ct)).ShouldBeTrue();
        }

        var paidTooEarly = await finance.PostAsJsonAsync($"/api/payment/admin/payouts/{payout.Id}/paid", new MarkPayoutPaidRequest("BOC-1"), Ct);
        paidTooEarly.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        (await finance.PostAsync($"/api/payment/admin/payouts/{payout.Id}/approve", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var paid = await finance.PostAsJsonAsync($"/api/payment/admin/payouts/{payout.Id}/paid", new MarkPayoutPaidRequest("BOC-20261110-01"), Ct);
        paid.StatusCode.ShouldBe(HttpStatusCode.OK);
        var detail = (await paid.Content.ReadFromJsonAsync<PayoutDetail>(Ct))!;
        detail.Payout.Status.ShouldBe(PayoutStatus.Paid);
        detail.Entries.ShouldContain(entry => entry.EntryType == LedgerEntryType.Payout && entry.Amount == -8500m);

        var message = await factory.Events.WaitForAsync<PayoutPaid>(item => item.PayoutId == payout.Id);
        message.NetAmount.ShouldBe(8500m);
        message.BankReference.ShouldBe("BOC-20261110-01");

        // What is left for the owner is the trip that has not run yet.
        using var owner = factory.Owner(ownerId);
        var balance = await owner.GetFromJsonAsync<Application.Admin.OwnerBalanceResponse>("/api/payment/owner/balance", Ct);
        balance!.Balance.ShouldBe(2700m);
        var mine = await owner.GetFromJsonAsync<PageOf<PayoutListItem>>("/api/payment/owner/payouts", Ct);
        mine!.Items.ShouldHaveSingleItem().Status.ShouldBe(PayoutStatus.Paid);
    }

    [Fact]
    public async Task An_owner_who_holds_more_cash_than_they_earned_is_carried_over()
    {
        var ownerId = Guid.NewGuid();
        await PayeeAsync(ownerId, withBank: true);
        await SeedBookingAsync(ownerId, fare: 5000m, commission: 500m, departureUtc: MidWeekUtc, cashCollected: 5100m);

        using var finance = factory.Finance();
        await GenerateAsync(finance);

        var payouts = await finance.GetFromJsonAsync<PageOf<PayoutListItem>>($"/api/payment/admin/payouts?ownerId={ownerId}", Ct);
        payouts!.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Approval_needs_a_bank_account_and_a_cancelled_payout_frees_its_lines()
    {
        var ownerId = Guid.NewGuid();
        await PayeeAsync(ownerId, withBank: false);
        await SeedBookingAsync(ownerId, fare: 6000m, commission: 600m, departureUtc: MidWeekUtc);

        using var finance = factory.Finance();
        await GenerateAsync(finance);
        var payout = await PayoutOfAsync(finance, ownerId);
        payout.HasBankAccount.ShouldBeFalse();

        var approve = await finance.PostAsync($"/api/payment/admin/payouts/{payout.Id}/approve", null, Ct);
        approve.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var cancelled = await finance.PostAsJsonAsync($"/api/payment/admin/payouts/{payout.Id}/cancel", new PayoutActionRequest("Waiting for bank details"), Ct);
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The owner adds a bank account; the next run for the week makes a new payout with the same lines.
        await PayeeAsync(ownerId, withBank: true);
        await GenerateAsync(finance);
        var again = await PayoutOfAsync(finance, ownerId, PayoutStatus.Draft);
        again.Id.ShouldNotBe(payout.Id);
        again.NetAmount.ShouldBe(5400m);
        again.HasBankAccount.ShouldBeTrue();
    }

    [Fact]
    public async Task The_settlement_report_lists_each_owner_with_the_bank_account()
    {
        var ownerId = Guid.NewGuid();
        await PayeeAsync(ownerId, withBank: true);
        await SeedBookingAsync(ownerId, fare: 2000m, commission: 200m, departureUtc: MidWeekUtc);
        using var finance = factory.Finance();
        await GenerateAsync(finance);

        var response = await finance.GetAsync($"/api/payment/admin/payouts/report?weekStart={Week:yyyy-MM-dd}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        var csv = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(Ct));
        csv.ShouldStartWith("﻿Week start,Week end,Owner");
        var row = csv.Split('\n').Single(line => line.Contains("Owner " + ownerId.ToString()[..4], StringComparison.Ordinal));
        row.ShouldContain("Bank of Ceylon,Jaffna,");
        row.ShouldContain("'0001234567");
        row.ShouldContain(",1800.00,LKR,Draft,");
    }

    [Fact]
    public async Task Weeks_must_start_on_monday_and_be_over()
    {
        using var finance = factory.Finance();
        var tuesday = await finance.PostAsJsonAsync("/api/payment/admin/payouts/generate", new GeneratePayoutsRequest(Week.AddDays(1)), Ct);
        tuesday.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        var thisWeek = PayoutService.WeekStart(DateOnly.FromDateTime(SriLankaTime.ToLocal(DateTime.UtcNow)));
        var notOver = await finance.PostAsJsonAsync("/api/payment/admin/payouts/generate", new GeneratePayoutsRequest(thisWeek), Ct);
        notOver.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        using var customer = factory.Customer(Guid.NewGuid());
        (await customer.GetAsync("/api/payment/admin/payouts", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Owners_see_their_earnings_for_a_period()
    {
        var ownerId = Guid.NewGuid();
        await SeedBookingAsync(ownerId, fare: 7000m, commission: 700m, departureUtc: MidWeekUtc);
        await SeedBookingAsync(ownerId, fare: 3000m, commission: 300m, departureUtc: MidWeekUtc, cashCollected: 3100m);

        using var owner = factory.Owner(ownerId);
        var earnings = await owner.GetFromJsonAsync<EarningsSummary>("/api/payment/owner/earnings?from=2026-11-02&to=2026-11-08", Ct);
        earnings!.Bookings.ShouldBe(2);
        earnings.Fares.ShouldBe(10000m);
        earnings.Commission.ShouldBe(1000m);
        earnings.CashCollected.ShouldBe(3100m);
        earnings.Earned.ShouldBe(5900m);

        var tooLong = await owner.GetAsync("/api/payment/owner/earnings?from=2025-01-01&to=2026-11-08", Ct);
        tooLong.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task Fleet_payee_updates_are_kept_for_payouts()
    {
        var ownerId = Guid.NewGuid();
        await factory.PublishAsync(new OwnerPayeeUpdated(ownerId, Guid.NewGuid(), "Vanni Travels", "+94771234567", "Hatton National Bank", "Vavuniya", "Vanni Travels", "112233445566"));
        await factory.WaitUntilAsync(db => db.Payees.AnyAsync(payee => payee.OwnerId == ownerId && payee.AccountNumber == "112233445566", Ct));
    }

    [Fact]
    public async Task Confirming_and_cancelling_report_the_commission_kept()
    {
        var reference = "PY-" + Convert.ToHexString(Guid.NewGuid().ToByteArray())[..8];
        var booking = new BookingCreated(
            Guid.NewGuid(), reference, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), ["1"], 5100m, 100m, "LKR", PaymentMethod.CashToDriver,
            DateTime.UtcNow.AddMinutes(10), TripType.Bus, DateTime.UtcNow.AddDays(3), 5000m, 0m, "Anu", "+94771112230", null, "ta");
        await factory.PublishAsync(booking);
        await factory.WaitUntilAsync(db => db.Charges.AnyAsync(charge => charge.Id == booking.BookingId, Ct));
        await factory.PublishAsync(new BookingConfirmed(booking.BookingId, reference, booking.TripId, booking.OwnerId, booking.PayerUserId, "Anu", "+94771112230", ["1"],
            booking.DepartureUtc, 5100m, "LKR", "ta", PaymentMethod.CashToDriver, "Jaffna", "Colombo", ["T1"]));

        (await factory.Events.WaitForAsync<BookingCommissionChanged>(item => item.BookingId == booking.BookingId)).CommissionAmount.ShouldBe(500m);

        await factory.PublishAsync(new BookingCancelled(booking.BookingId, reference, booking.TripId, booking.PayerUserId, ["1"], "Customer", 0m, "LKR"));
        (await factory.Events.WaitForAsync<BookingCommissionChanged>(item => item.BookingId == booking.BookingId && item.CommissionAmount == 0m)).OwnerId.ShouldBe(booking.OwnerId);
    }

    private async Task<PayoutRunResponse> GenerateAsync(HttpClient finance)
    {
        var response = await finance.PostAsJsonAsync("/api/payment/admin/payouts/generate", new GeneratePayoutsRequest(Week), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<PayoutRunResponse>(Ct))!;
    }

    private static async Task<PayoutListItem> PayoutOfAsync(HttpClient finance, Guid ownerId, PayoutStatus? status = null)
    {
        var page = await finance.GetFromJsonAsync<PageOf<PayoutListItem>>($"/api/payment/admin/payouts?ownerId={ownerId}" + (status is null ? string.Empty : $"&status={status}"), Ct);
        return page!.Items.ShouldHaveSingleItem();
    }

    private async Task PayeeAsync(Guid ownerId, bool withBank)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var payee = await db.Payees.FirstOrDefaultAsync(item => item.OwnerId == ownerId, Ct);
        if (payee is null)
        {
            payee = new OwnerPayee(ownerId);
            db.Payees.Add(payee);
        }

        payee.Update("Owner " + ownerId.ToString()[..4], "+94770001122",
            withBank ? "Bank of Ceylon" : null, withBank ? "Jaffna" : null, withBank ? "Owner" : null, withBank ? "0001234567" : null, DateTime.UtcNow);
        await db.SaveChangesAsync(Ct);
    }

    /// <summary>A confirmed booking whose fare and commission were posted mid-week, optionally with cash collected.</summary>
    private async Task<Guid> SeedBookingAsync(Guid ownerId, decimal fare, decimal commission, DateTime departureUtc, decimal? cashCollected = null)
    {
        var bookingId = Guid.NewGuid();
        var tripId = Guid.NewGuid();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        db.Charges.Add(new BookingCharge(
            bookingId, "PY-" + Convert.ToHexString(bookingId.ToByteArray())[..8], tripId, ownerId, Guid.NewGuid(), TripType.Bus,
            cashCollected is null ? PaymentMethod.PayHere : PaymentMethod.CashToDriver, 2, fare, 100m, 0m, fare + 100m, "LKR",
            null, departureUtc, "Anu", "+94771112230", null, "ta"));
        db.Ledger.Add(new OwnerLedgerEntry(ownerId, LedgerEntryType.Fare, fare, "Fare", MidWeekUtc, bookingId, tripId));
        db.Ledger.Add(new OwnerLedgerEntry(ownerId, LedgerEntryType.Commission, -commission, "Commission", MidWeekUtc, bookingId, tripId));
        if (cashCollected is { } cash)
        {
            db.Ledger.Add(new OwnerLedgerEntry(ownerId, LedgerEntryType.CashCollected, -cash, "Cash", MidWeekUtc, bookingId, tripId));
        }

        await db.SaveChangesAsync(Ct);
        return bookingId;
    }

    private sealed record PageOf<T>(List<T> Items, int Page, int PageSize, int TotalCount);
}
