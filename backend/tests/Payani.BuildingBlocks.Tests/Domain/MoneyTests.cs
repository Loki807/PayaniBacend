using Payani.BuildingBlocks.Domain;

namespace Payani.BuildingBlocks.Tests.Domain;

public sealed class MoneyTests
{
    [Fact]
    public void Of_rounds_to_cents_and_defaults_to_lkr()
    {
        var money = Money.Of(1250.555m);

        money.Amount.ShouldBe(1250.56m);
        money.Currency.ShouldBe(Money.Lkr);
    }

    [Fact]
    public void Negative_amounts_are_rejected()
    {
        var exception = Should.Throw<DomainException>(() => Money.Of(-1m));
        exception.Code.ShouldBe("money.negative");
    }

    [Fact]
    public void Seat_price_times_seats_plus_fee_gives_total()
    {
        var seatPrice = Money.Of(2500m);
        var bookingFee = Money.Of(50m);

        var total = seatPrice.Multiply(3).Add(bookingFee.Multiply(3));

        total.ShouldBe(Money.Of(7650m));
    }

    [Theory]
    [InlineData(7650, 10, 765)]
    [InlineData(2500, 12.5, 312.5)]
    [InlineData(999, 0, 0)]
    public void Percentage_computes_commission(decimal amount, decimal percent, decimal expected)
    {
        Money.Of(amount).Percentage(percent).Amount.ShouldBe(expected);
    }

    [Fact]
    public void Percentage_outside_0_to_100_is_rejected()
    {
        Should.Throw<DomainException>(() => Money.Of(100m).Percentage(101m));
    }

    [Fact]
    public void Different_currencies_cannot_be_added()
    {
        var exception = Should.Throw<DomainException>(() => Money.Of(10m, "LKR").Add(Money.Of(10m, "USD")));
        exception.Code.ShouldBe("money.currency_mismatch");
    }

    [Fact]
    public void Subtracting_below_zero_is_rejected()
    {
        Should.Throw<DomainException>(() => Money.Of(10m).Subtract(Money.Of(20m)));
    }

    [Fact]
    public void Equal_amounts_are_equal_values()
    {
        (Money.Of(100m) == Money.Of(100.00m)).ShouldBeTrue();
        Money.Of(100m).GetHashCode().ShouldBe(Money.Of(100m).GetHashCode());
    }
}
