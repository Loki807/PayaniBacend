namespace Payani.BuildingBlocks.Domain;

/// <summary>An amount of money. Payani works in LKR; amounts are rounded to 2 decimal places (cents).</summary>
public sealed class Money : ValueObject
{
    public const string Lkr = "LKR";

    private Money(decimal amount, string currency)
    {
        Amount = amount;
        Currency = currency;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public static Money Zero(string currency = Lkr) => new(0m, currency);

    public static Money Of(decimal amount, string currency = Lkr)
    {
        if (amount < 0)
        {
            throw new DomainException("money.negative", "An amount of money cannot be negative.");
        }

        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3)
        {
            throw new DomainException("money.currency", "Currency must be a 3-letter ISO code.");
        }

        return new Money(decimal.Round(amount, 2, MidpointRounding.AwayFromZero), currency.ToUpperInvariant());
    }

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return Of(Amount + other.Amount, Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);
        return Of(Amount - other.Amount, Currency);
    }

    public Money Multiply(int quantity)
    {
        if (quantity < 0)
        {
            throw new DomainException("money.quantity", "Quantity cannot be negative.");
        }

        return Of(Amount * quantity, Currency);
    }

    /// <summary>Returns the given percentage of this amount, for example a commission of 10.5%.</summary>
    public Money Percentage(decimal percent)
    {
        if (percent is < 0 or > 100)
        {
            throw new DomainException("money.percent", "Percentage must be between 0 and 100.");
        }

        return Of(Amount * percent / 100m, Currency);
    }

    public override string ToString() => $"{Currency} {Amount:N2}";

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Amount;
        yield return Currency;
    }

    private void EnsureSameCurrency(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Currency != Currency)
        {
            throw new DomainException("money.currency_mismatch", $"Cannot combine {Currency} with {other.Currency}.");
        }
    }
}
