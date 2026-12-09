using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Payment.Application.Admin;
using Payani.Payment.Application.Checkout;
using Payani.Payment.Application.Refunds;
using Payani.Payment.Domain;

namespace Payani.Payment.IntegrationTests;

public sealed class PaymentFlowTests(PaymentApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Checkout_fields_are_signed_for_payhere()
    {
        var (booking, customer) = await NewBookingAsync();

        var checkout = await StartCheckoutAsync(customer, booking);

        checkout.Fields["merchant_id"].ShouldBe(PaymentApiFactory.MerchantId);
        checkout.Fields["amount"].ShouldBe("6500.00");
        checkout.Fields["currency"].ShouldBe("LKR");
        checkout.Fields["order_id"].ShouldBe($"{booking.BookingReference}-1");
        checkout.Fields["hash"].ShouldBe(PayHereSignature.CheckoutHash(PaymentApiFactory.MerchantId, checkout.OrderId, 6500m, "LKR", PaymentApiFactory.MerchantSecret));
        checkout.Fields["return_url"].ShouldBe($"https://payani.test/booking/{booking.BookingId}/done");
        checkout.ActionUrl.ShouldEndWith("/api/payment/simulator/checkout");
    }

    [Fact]
    public async Task Someone_else_cannot_pay_or_see_a_booking()
    {
        var (booking, _) = await NewBookingAsync();
        using var stranger = factory.Customer(Guid.NewGuid());

        var response = await stranger.PostAsJsonAsync("/api/payment/checkout", new StartCheckoutRequest(booking.BookingId), Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_signed_success_notification_pays_the_booking_once()
    {
        var (booking, customer) = await NewBookingAsync();
        var checkout = await StartCheckoutAsync(customer, booking);
        var form = Notification(checkout.OrderId, "6500.00", "2", "320027150501");

        (await PostNotifyAsync(form)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await PostNotifyAsync(form)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var paid = await factory.Events.WaitForAsync<PaymentSucceeded>(message => message.BookingId == booking.BookingId);
        paid.Amount.ShouldBe(6500m);
        paid.ProviderReference.ShouldBe("320027150501");
        await Task.Delay(500, Ct);
        factory.Events.All<PaymentSucceeded>().Count(message => message.BookingId == booking.BookingId).ShouldBe(1);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.PaymentDbContext>();
        (await db.Notifications.CountAsync(item => item.OrderId == checkout.OrderId, Ct)).ShouldBe(1);
        (await db.Charges.SingleAsync(item => item.Id == booking.BookingId, Ct)).PaidByPaymentId.ShouldBe(checkout.PaymentId);
    }

    [Fact]
    public async Task A_forged_or_wrong_amount_notification_changes_nothing()
    {
        var (booking, customer) = await NewBookingAsync();
        var checkout = await StartCheckoutAsync(customer, booking);
        var forged = Notification(checkout.OrderId, "6500.00", "2", "320000000001");
        forged["md5sig"] = "00000000000000000000000000000000";

        (await PostNotifyAsync(forged)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PostNotifyAsync(Notification(checkout.OrderId, "10.00", "2", "320000000002"))).StatusCode.ShouldBe(HttpStatusCode.OK);

        await Task.Delay(500, Ct);
        factory.Events.All<PaymentSucceeded>().ShouldNotContain(message => message.BookingId == booking.BookingId);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.PaymentDbContext>();
        (await db.Payments.SingleAsync(item => item.Id == checkout.PaymentId, Ct)).Status.ShouldBe(PaymentStatus.Initiated);
        (await db.Notifications.SingleAsync(item => item.OrderId == checkout.OrderId, Ct)).ProcessingError.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_second_successful_payment_for_the_same_booking_is_refunded()
    {
        var (booking, customer) = await NewBookingAsync();
        var first = await StartCheckoutAsync(customer, booking);
        var second = await StartCheckoutAsync(customer, booking);
        second.OrderId.ShouldBe($"{booking.BookingReference}-2");

        await PostNotifyAsync(Notification(first.OrderId, "6500.00", "2", "320000000011"));
        await PostNotifyAsync(Notification(second.OrderId, "6500.00", "2", "320000000012"));

        await RunRefundsAsync();
        var refund = await factory.Events.WaitForAsync<RefundIssued>(message => message.PaymentId == second.PaymentId);
        refund.Amount.ShouldBe(6500m);
        factory.Events.All<PaymentSucceeded>().Count(message => message.BookingId == booking.BookingId).ShouldBe(1);
    }

    [Fact]
    public async Task Simulator_pays_and_returns_to_the_configured_page()
    {
        var (booking, customer) = await NewBookingAsync();
        var checkout = await StartCheckoutAsync(customer, booking);
        using var browser = factory.Anonymous();

        var page = await browser.PostAsync("/api/payment/simulator/checkout", new FormUrlEncodedContent(checkout.Fields), Ct);
        page.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await page.Content.ReadAsStringAsync(Ct)).ShouldContain("LKR 6500.00");

        var done = await browser.PostAsync("/api/payment/simulator/complete", new FormUrlEncodedContent(new Dictionary<string, string> { ["order_id"] = checkout.OrderId, ["outcome"] = "paid" }), Ct);

        done.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        done.Headers.Location!.ToString().ShouldBe($"https://payani.test/booking/{booking.BookingId}/done");
        await factory.Events.WaitForAsync<PaymentSucceeded>(message => message.BookingId == booking.BookingId);
    }

    [Fact]
    public async Task Confirmation_and_cancellation_keep_the_operator_ledger_and_refund_the_customer()
    {
        var (booking, customer) = await NewBookingAsync();
        var checkout = await StartCheckoutAsync(customer, booking);
        await PostNotifyAsync(Notification(checkout.OrderId, "6500.00", "2", "320000000021"));
        await factory.PublishAsync(Confirmed(booking));
        await factory.WaitUntilAsync(db => db.Ledger.AnyAsync(entry => entry.BookingId == booking.BookingId, Ct));

        await factory.PublishAsync(new BookingCancelled(booking.BookingId, booking.BookingReference, booking.TripId, booking.PayerUserId, ["1", "2"], "Plans changed", 3200m, "LKR"));
        await factory.WaitUntilAsync(db => db.Refunds.AnyAsync(refund => refund.BookingId == booking.BookingId, Ct));
        await RunRefundsAsync();

        (await factory.Events.WaitForAsync<RefundIssued>(message => message.BookingId == booking.BookingId)).Amount.ShouldBe(3200m);
        using var owner = factory.Owner(booking.OwnerId);
        var balance = await owner.GetFromJsonAsync<OwnerBalanceResponse>("/api/payment/owner/balance", Ct);
        balance!.Fares.ShouldBe(6400m);
        balance.Commission.ShouldBe(-640m + 320m);
        balance.Refunds.ShouldBe(-3200m);
        balance.Balance.ShouldBe(2880m);
        using var finance = factory.Finance();
        var detail = await finance.GetFromJsonAsync<PaymentDetail>($"/api/payment/admin/payments/{checkout.PaymentId}", Ct);
        detail!.Payment.Status.ShouldBe(PaymentStatus.PartiallyRefunded);
        detail.Refunds.Single().Status.ShouldBe(RefundStatus.Succeeded);
    }

    [Fact]
    public async Task Cash_bookings_post_commission_and_the_cash_held()
    {
        var (booking, _) = await NewBookingAsync(PaymentMethod.CashToDriver);
        await factory.PublishAsync(Confirmed(booking));
        await factory.WaitUntilAsync(db => db.Ledger.AnyAsync(entry => entry.BookingId == booking.BookingId, Ct));

        await factory.PublishAsync(new BookingCashCollected(booking.BookingId, booking.OwnerId, 6500m, "LKR", DateTime.UtcNow));
        await factory.WaitUntilAsync(db => db.Ledger.AnyAsync(entry => entry.BookingId == booking.BookingId && entry.EntryType == LedgerEntryType.CashCollected, Ct));

        using var finance = factory.Finance();
        var balance = await finance.GetFromJsonAsync<OwnerBalanceResponse>($"/api/payment/admin/owners/{booking.OwnerId}/balance", Ct);
        balance!.Balance.ShouldBe(-740m);
    }

    [Fact]
    public async Task Finance_switches_payment_methods_and_booking_is_told()
    {
        using var finance = factory.Finance();

        var bad = await finance.PutAsJsonAsync("/api/payment/admin/settings", new UpdatePaymentSettingsRequest(false, false, 1000m), Ct);
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var ok = await finance.PutAsJsonAsync("/api/payment/admin/settings", new UpdatePaymentSettingsRequest(true, true, 30000m), Ct);
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await factory.Events.WaitForAsync<PaymentSettingsChanged>(message => message.CashLimitPerBooking == 30000m)).CashEnabled.ShouldBeTrue();
    }

    [Fact]
    public async Task Commission_can_be_set_per_operator()
    {
        var ownerId = Guid.NewGuid();
        using var finance = factory.Finance();
        var response = await finance.PostAsJsonAsync("/api/payment/admin/commission-rates", new CreateCommissionRateRequest(7.5m, new DateOnly(2026, 1, 1), null, ownerId, "Launch partner"), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (booking, _) = await NewBookingAsync(ownerId: ownerId);

        await factory.PublishAsync(Confirmed(booking));
        await factory.WaitUntilAsync(db => db.Charges.AnyAsync(charge => charge.Id == booking.BookingId && charge.PostedToLedger, Ct));

        using var scope = factory.Services.CreateScope();
        var charge = await scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.PaymentDbContext>().Charges.SingleAsync(item => item.Id == booking.BookingId, Ct);
        charge.CommissionPercent.ShouldBe(7.5m);
        charge.CommissionAmount.ShouldBe(480m);
    }

    [Fact]
    public async Task Customers_cannot_use_finance_endpoints()
    {
        using var customer = factory.Customer(Guid.NewGuid());

        (await customer.GetAsync("/api/payment/admin/payments", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await customer.GetAsync("/api/payment/owner/balance", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<(BookingCreated Booking, HttpClient Customer)> NewBookingAsync(PaymentMethod method = PaymentMethod.PayHere, Guid? ownerId = null)
    {
        var userId = Guid.NewGuid();
        var reference = "PY-" + Convert.ToHexString(Guid.NewGuid().ToByteArray())[..8];
        var booking = new BookingCreated(
            Guid.NewGuid(), reference, Guid.NewGuid(), ownerId ?? Guid.NewGuid(), userId, ["1", "2"], 6500m, 100m, "LKR", method,
            DateTime.UtcNow.AddMinutes(10), TripType.Bus, DateTime.UtcNow.AddDays(2), 6400m, 0m, "Anu Selvan", "+94771112230", "anu@example.com", "ta");
        await factory.PublishAsync(booking);
        await factory.WaitUntilAsync(db => db.Charges.AnyAsync(charge => charge.Id == booking.BookingId, Ct));
        return (booking, factory.Customer(userId));
    }

    private static BookingConfirmed Confirmed(BookingCreated booking) =>
        new(booking.BookingId, booking.BookingReference, booking.TripId, booking.OwnerId, booking.PayerUserId, "Anu Selvan", "+94771112230", ["1", "2"],
            booking.DepartureUtc, booking.TotalAmount, "LKR", "ta", booking.PaymentMethod, "Colombo", "Jaffna", ["T1", "T2"]);

    private static async Task<CheckoutResponse> StartCheckoutAsync(HttpClient customer, BookingCreated booking)
    {
        var response = await customer.PostAsJsonAsync("/api/payment/checkout", new StartCheckoutRequest(booking.BookingId), Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await response.Content.ReadFromJsonAsync<CheckoutResponse>(Ct))!;
    }

    private Task<HttpResponseMessage> PostNotifyAsync(Dictionary<string, string> form) =>
        factory.Anonymous().PostAsync("/api/payment/webhooks/payhere", new FormUrlEncodedContent(form), Ct);

    private async Task RunRefundsAsync()
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<RefundProcessor>().ProcessQueuedAsync(Ct);
    }

    private static Dictionary<string, string> Notification(string orderId, string amount, string status, string paymentId) => new()
    {
        ["merchant_id"] = PaymentApiFactory.MerchantId,
        ["order_id"] = orderId,
        ["payment_id"] = paymentId,
        ["payhere_amount"] = amount,
        ["payhere_currency"] = "LKR",
        ["status_code"] = status,
        ["status_message"] = "Successfully completed the payment.",
        ["method"] = "VISA",
        ["card_no"] = "************1292",
        ["md5sig"] = PayHereSignature.NotifySignature(PaymentApiFactory.MerchantId, orderId, amount, "LKR", status, PaymentApiFactory.MerchantSecret),
    };
}
