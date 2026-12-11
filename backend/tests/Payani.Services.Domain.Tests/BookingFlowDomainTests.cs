using Payani.Booking.Domain;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Payment.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;

namespace Payani.Services.Domain.Tests;

public sealed class RefundTermsTests
{
    private static readonly DateTime Departure = new(2026, 12, 20, 15, 30, 0, DateTimeKind.Utc);

    private static BookingEntity PaidBooking(decimal discount = 0m)
    {
        var booking = BookingEntity.CreatePending(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, Departure, PaymentMethod.PayHere,
            new BookingContact("Anu", "+94771112230", null, false, "en"),
            [new PassengerSeat("Anu", "+94771112230", PassengerGender.Female, "1"), new PassengerSeat("Siva", "+94771112231", PassengerGender.Male, "2")],
            seatPrice: 3200m, bookingFeePerSeat: 50m, holdId: Guid.NewGuid(), holdExpiresAt: Departure.AddDays(-3),
            journey: new BookingJourney(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Colombo", "Jaffna", "Colombo to Jaffna", "Yarl Express", null, null, Departure.AddHours(8),
                [new RefundRule(24, 90m), new RefundRule(6, 50m), new RefundRule(0, 0m)]));
        if (discount > 0)
        {
            booking.ApplyDiscount("WELCOME10", discount);
        }

        booking.Confirm(Departure.AddDays(-3), paid: true);
        return booking;
    }

    [Theory]
    [InlineData(48, 5760)] // 90% of 6400
    [InlineData(24, 5760)]
    [InlineData(10, 3200)] // 50%
    [InlineData(6, 3200)]
    [InlineData(2, 0)]
    public void Refund_follows_the_notice_given(int hoursBefore, decimal expected)
    {
        PaidBooking().RefundDue(Departure.AddHours(-hoursBefore)).ShouldBe(expected);
    }

    [Fact]
    public void Refund_is_on_the_fare_paid_and_never_includes_the_booking_fee()
    {
        var booking = PaidBooking(discount: 500m);

        booking.TotalAmount.ShouldBe(6000m);
        booking.RefundDue(Departure.AddDays(-2)).ShouldBe(5310m); // 90% of (6400 - 500)
        booking.FullRefundDue().ShouldBe(6000m);
    }

    [Fact]
    public void Terms_are_kept_on_the_booking()
    {
        var booking = PaidBooking();

        booking.RefundTerms.ShouldBe("24:90;6:50;0:0");
        BookingEntity.ParseTerms(booking.RefundTerms).Select(rule => rule.Percent).ShouldBe([90m, 50m, 0m]);
    }

    [Fact]
    public void Cancelling_a_cash_booking_clears_the_cash_due()
    {
        var booking = BookingEntity.CreatePending(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, Departure, PaymentMethod.CashToDriver,
            new BookingContact("Anu", "+94771112230", null, false, "en"),
            [new PassengerSeat("Anu", "+94771112230", PassengerGender.Female, "1")],
            seatPrice: 3200m, bookingFeePerSeat: 50m, holdId: null, holdExpiresAt: null);
        booking.Confirm(Departure.AddDays(-1), paid: false);
        booking.PaymentState.ShouldBe(PaymentState.CashDue);

        booking.Cancel(null, "Plans changed", 0m, Departure.AddDays(-1));

        booking.PaymentState.ShouldBe(PaymentState.Unpaid);
        booking.Seats.ShouldAllBe(seat => !seat.IsActive);
    }

    [Fact]
    public void A_payment_after_expiry_is_refunded_in_full_once()
    {
        var booking = BookingEntity.CreatePending(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, Departure, PaymentMethod.PayHere,
            new BookingContact("Anu", "+94771112230", null, false, "en"),
            [new PassengerSeat("Anu", "+94771112230", PassengerGender.Female, "1")],
            seatPrice: 3200m, bookingFeePerSeat: 50m, holdId: Guid.NewGuid(), holdExpiresAt: Departure.AddDays(-1));
        booking.Expire();

        booking.AcceptLatePayment().ShouldBe(3250m);
        booking.PaymentState.ShouldBe(PaymentState.Refunded);
        booking.AcceptLatePayment().ShouldBe(0m);
    }
}

public sealed class BookingChargeTests
{
    private static readonly DateTime Now = new(2026, 12, 9, 5, 0, 0, DateTimeKind.Utc);

    private static BookingCharge Charge(PaymentMethod method = PaymentMethod.PayHere, decimal discount = 0m) => new(
        Guid.NewGuid(), "PY-ABCD1234", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, method, 2,
        seatSubtotal: 6400m, bookingFee: 100m, discountAmount: discount, totalAmount: 6500m - discount, "LKR",
        Now.AddMinutes(10), Now.AddDays(1), "Anu Selvan", "+94771112230", null, "ta");

    [Fact]
    public void Confirming_posts_the_fare_and_commission_once()
    {
        var charge = Charge();

        var entries = charge.Confirm(10m, Now);
        charge.Confirm(10m, Now).ShouldBeEmpty();

        entries.Select(entry => (entry.EntryType, entry.Amount)).ShouldBe([(LedgerEntryType.Fare, 6400m), (LedgerEntryType.Commission, -640m)]);
        charge.CommissionAmount.ShouldBe(640m);
    }

    [Fact]
    public void A_half_refund_takes_back_half_the_fare_and_returns_half_the_commission()
    {
        var charge = Charge();
        charge.Confirm(10m, Now);

        var entries = charge.Cancel(3200m, Now);

        entries.Select(entry => (entry.EntryType, entry.Amount)).ShouldBe([(LedgerEntryType.Refund, -3200m), (LedgerEntryType.Commission, 320m)]);
        charge.Cancel(3200m, Now).ShouldBeEmpty();
    }

    [Fact]
    public void A_full_refund_after_a_promo_reverses_everything_the_operator_earned()
    {
        var charge = Charge(discount: 500m);
        charge.Confirm(10m, Now);

        var entries = charge.Cancel(6000m, Now);

        entries.Sum(entry => entry.Amount).ShouldBe(-(6400m - 640m));
    }

    [Fact]
    public void A_late_cancellation_without_refund_leaves_the_operator_paid()
    {
        var charge = Charge();
        charge.Confirm(10m, Now);

        charge.Cancel(0m, Now).ShouldBeEmpty();
        charge.Status.ShouldBe(ChargeStatus.Cancelled);
    }

    [Fact]
    public void Cash_bookings_show_the_cash_the_operator_holds()
    {
        var charge = Charge(PaymentMethod.CashToDriver);
        var posted = charge.Confirm(10m, Now).Sum(entry => entry.Amount);

        var cash = charge.RecordCashCollected(6500m, Now);

        cash.ShouldNotBeNull();
        cash.Amount.ShouldBe(-6500m);
        (posted + cash.Amount).ShouldBe(-740m); // the operator owes Payani the commission and the booking fee
        charge.RecordCashCollected(6500m, Now).ShouldBeNull();
    }

    [Fact]
    public void An_uncollected_cash_booking_that_is_cancelled_is_reversed_in_full()
    {
        var charge = Charge(PaymentMethod.CashToDriver);
        var posted = charge.Confirm(10m, Now).Sum(entry => entry.Amount);

        var reversed = charge.Cancel(0m, Now).Sum(entry => entry.Amount);

        (posted + reversed).ShouldBe(0m);
    }

    [Fact]
    public void Only_the_first_payment_pays_the_booking()
    {
        var charge = Charge();
        var first = Guid.NewGuid();

        charge.MarkPaid(first).ShouldBeTrue();
        charge.MarkPaid(first).ShouldBeTrue();
        charge.MarkPaid(Guid.NewGuid()).ShouldBeFalse();
        charge.CanCheckout(Now).ShouldBeFalse();
    }

    [Fact]
    public void Checkout_closes_when_the_hold_runs_out()
    {
        var charge = Charge();

        charge.CanCheckout(Now).ShouldBeTrue();
        charge.CanCheckout(Now.AddMinutes(11)).ShouldBeFalse();
    }
}

public sealed class PayHereSignatureTests
{
    // Expected values computed independently: UPPER(MD5(...)) with Python's hashlib.
    [Fact]
    public void Checkout_hash_matches_payhere_formula()
    {
        PayHereSignature.CheckoutHash("1211149", "PY-ABCD1234-1", 3250m, "LKR", "MySecret123").ShouldBe("60E06EA4B9EE9D1946D6AE46DC21DFB0");
    }

    [Fact]
    public void Notify_signature_is_checked()
    {
        PayHereSignature.IsValidNotify("1211149", "PY-ABCD1234-1", "3250.00", "LKR", "2", "d84d7f02a5e210040114545af78d133f", "MySecret123").ShouldBeTrue();
        PayHereSignature.IsValidNotify("1211149", "PY-ABCD1234-1", "3250.00", "LKR", "2", "D84D7F02A5E210040114545AF78D133F", "OtherSecret").ShouldBeFalse();
        PayHereSignature.IsValidNotify("1211149", "PY-ABCD1234-1", "1.00", "LKR", "2", "D84D7F02A5E210040114545AF78D133F", "MySecret123").ShouldBeFalse();
    }

    [Fact]
    public void Amounts_use_two_decimals_without_separators()
    {
        PayHereSignature.FormatAmount(12500m).ShouldBe("12500.00");
        PayHereSignature.FormatAmount(99.5m).ShouldBe("99.50");
    }
}
