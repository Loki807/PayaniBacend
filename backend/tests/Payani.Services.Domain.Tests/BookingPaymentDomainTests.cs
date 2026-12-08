using Payani.Booking.Domain;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Domain;
using BookingEntity = Payani.Booking.Domain.Booking;
using PaymentEntity = Payani.Payment.Domain.Payment;

namespace Payani.Services.Domain.Tests;

public sealed class BookingTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private static BookingEntity TwoSeats(PaymentMethod method = PaymentMethod.PayHere) => BookingEntity.CreatePending(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, Now.AddDays(2), method,
        new BookingContact("Kavitha Rajan", "+94771234567", null, false, "ta"),
        [
            new PassengerSeat("Kavitha Rajan", "+94771234567", PassengerGender.Female, "a1"),
            new PassengerSeat("Arun Rajan", "+94771234568", PassengerGender.Male, "A2"),
        ],
        seatPrice: 2500m, bookingFeePerSeat: 50m, holdId: Guid.NewGuid(), holdExpiresAt: Now.AddMinutes(10));

    [Fact]
    public void Totals_include_the_booking_fee_per_seat()
    {
        var booking = TwoSeats();

        booking.SeatSubtotal.ShouldBe(5000m);
        booking.BookingFee.ShouldBe(100m);
        booking.TotalAmount.ShouldBe(5100m);
        booking.Reference.ShouldMatch("^PY-[A-Z0-9]{8}$");
        booking.Seats.Select(seat => seat.SeatNumber).ShouldBe(["A1", "A2"]);
    }

    [Fact]
    public void The_same_seat_cannot_be_given_to_two_passengers()
    {
        Should.Throw<DomainException>(() => BookingEntity.CreatePending(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.Bus, Now, PaymentMethod.PayHere,
            new BookingContact("A", "+94771234567", null, false, "en"),
            [new PassengerSeat("A", "+94771234567", PassengerGender.Unspecified, "A1"), new PassengerSeat("B", "+94771234568", PassengerGender.Unspecified, "a1")],
            2500m, 50m, null, null));
    }

    [Fact]
    public void Cash_bookings_start_with_cash_due()
    {
        var booking = TwoSeats(PaymentMethod.CashToDriver);

        booking.PaymentState.ShouldBe(PaymentState.CashDue);
        booking.Confirm(Now, paid: false);
        booking.Status.ShouldBe(BookingStatus.Confirmed);
        booking.MarkCashCollected();
        booking.PaymentState.ShouldBe(PaymentState.CashCollected);
    }

    [Fact]
    public void Cancelling_frees_the_seats_and_records_a_partial_refund()
    {
        var booking = TwoSeats();
        booking.Confirm(Now, paid: true);

        booking.Cancel(booking.PayerUserId, "Plans changed", refundAmount: 4500m, Now.AddHours(1));

        booking.Status.ShouldBe(BookingStatus.Cancelled);
        booking.PaymentState.ShouldBe(PaymentState.PartiallyRefunded);
        booking.Seats.ShouldAllBe(seat => !seat.IsActive);
        Should.Throw<DomainException>(() => booking.Cancel(null, "again", 0, Now));
    }

    [Fact]
    public void Refund_cannot_be_more_than_was_paid()
    {
        var booking = TwoSeats();
        booking.Confirm(Now, paid: true);

        Should.Throw<DomainException>(() => booking.Cancel(null, "x", 6000m, Now));
    }

    [Fact]
    public void An_expired_hold_releases_the_seats()
    {
        var booking = TwoSeats();

        booking.Expire();

        booking.Status.ShouldBe(BookingStatus.Expired);
        booking.Seats.ShouldAllBe(seat => !seat.IsActive);
    }
}

public sealed class TripInventoryTests
{
    [Fact]
    public void Seats_cannot_be_oversold()
    {
        var inventory = new TripInventory(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), TripType.SharedVan, "Jaffna", "Colombo", DateTime.UtcNow.AddDays(1), 14, 3000m, "LKR");

        inventory.ReserveSeats(13);
        inventory.AvailableSeats.ShouldBe(1);
        Should.Throw<DomainException>(() => inventory.ReserveSeats(2));
        inventory.ReleaseSeats(3);
        inventory.AvailableSeats.ShouldBe(4);
    }
}

public sealed class PaymentTests
{
    private static readonly DateTime Now = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    private static PaymentEntity Start() =>
        PaymentEntity.Start(Guid.NewGuid(), "PY-7KQ9M2XA", 1, Guid.NewGuid(), Guid.NewGuid(), PaymentMethod.PayHere, 5100m);

    [Fact]
    public void Order_id_is_the_reference_and_attempt()
    {
        Start().OrderId.ShouldBe("PY-7KQ9M2XA-1");
    }

    [Fact]
    public void A_repeated_success_notification_changes_nothing()
    {
        var payment = Start();

        payment.Succeed("320032", "VISA", "************4242", 5100m, Now).ShouldBeTrue();
        payment.Succeed("320032", "VISA", "************4242", 5100m, Now).ShouldBeFalse();
        payment.Status.ShouldBe(PaymentStatus.Succeeded);
    }

    [Fact]
    public void A_wrong_amount_is_rejected()
    {
        Should.Throw<DomainException>(() => Start().Succeed("1", "VISA", null, 100m, Now));
    }

    [Fact]
    public void A_late_failure_does_not_undo_a_success()
    {
        var payment = Start();
        payment.Succeed("1", "VISA", null, 5100m, Now);

        payment.Fail(PaymentStatus.Failed, "late", Now).ShouldBeFalse();
        payment.Status.ShouldBe(PaymentStatus.Succeeded);
    }

    [Fact]
    public void Refunds_cannot_exceed_the_payment()
    {
        var payment = Start();
        payment.Succeed("1", "VISA", null, 5100m, Now);

        payment.RecordRefund(4590m);
        Should.Throw<DomainException>(() => payment.RecordRefund(600m));
    }

    [Fact]
    public void The_most_specific_commission_rate_wins()
    {
        var owner = Guid.NewGuid();
        var from = new DateOnly(2026, 12, 1);
        CommissionRate[] rates =
        [
            new(10m, from),
            new(8m, from, TripType.Bus),
            new(6m, from, TripType.Bus, owner),
        ];

        CommissionRate.Resolve(rates, owner, TripType.Bus, from.AddDays(5))!.Percent.ShouldBe(6m);
        CommissionRate.Resolve(rates, Guid.NewGuid(), TripType.Bus, from.AddDays(5))!.Percent.ShouldBe(8m);
        CommissionRate.Resolve(rates, owner, TripType.SharedVan, from.AddDays(5))!.Percent.ShouldBe(10m);
        CommissionRate.Resolve(rates, owner, TripType.Bus, from.AddDays(-1)).ShouldBeNull();
        Should.Throw<DomainException>(() => new CommissionRate(60m, from));
    }
}
