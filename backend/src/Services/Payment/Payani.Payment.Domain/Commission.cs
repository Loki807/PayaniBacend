using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Payment.Domain;

/// <summary>
/// Payani's commission percentage. The most specific active rate wins: owner + trip type, then owner, then trip type,
/// then the platform default (no owner, no trip type).
/// </summary>
public sealed class CommissionRate : AggregateRoot
{
    private CommissionRate()
    {
    }

    public CommissionRate(decimal percent, DateOnly effectiveFrom, TripType? tripType = null, Guid? ownerId = null, string? notes = null)
        : base(Guid.NewGuid())
    {
        if (percent is < 0 or > 50)
        {
            throw new DomainException("commission.percent", "Commission must be between 0% and 50%.");
        }

        Percent = percent;
        EffectiveFrom = effectiveFrom;
        TripType = tripType;
        OwnerId = ownerId;
        Notes = notes;
    }

    public decimal Percent { get; private set; }

    public TripType? TripType { get; private set; }

    public Guid? OwnerId { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }

    public DateOnly? EffectiveTo { get; private set; }

    public string? Notes { get; private set; }

    public void End(DateOnly lastDay) => EffectiveTo = lastDay;

    public int Specificity => (OwnerId is null ? 0 : 2) + (TripType is null ? 0 : 1);

    public bool AppliesTo(Guid ownerId, TripType tripType, DateOnly date) =>
        date >= EffectiveFrom && (EffectiveTo is null || date <= EffectiveTo)
        && (OwnerId is null || OwnerId == ownerId)
        && (TripType is null || TripType == tripType);

    /// <summary>Picks the rate to use for a booking.</summary>
    public static CommissionRate? Resolve(IEnumerable<CommissionRate> rates, Guid ownerId, TripType tripType, DateOnly date) =>
        rates.Where(rate => rate.AppliesTo(ownerId, tripType, date))
            .OrderByDescending(rate => rate.Specificity)
            .ThenByDescending(rate => rate.EffectiveFrom)
            .FirstOrDefault();
}

/// <summary>Payment switches the admin controls, such as turning cash payments on or off. One row (Id 1).</summary>
public sealed class PaymentSettings
{
    public const int SingletonId = 1;

    private PaymentSettings()
    {
    }

    public PaymentSettings(bool cashEnabled, bool payHereEnabled)
    {
        Id = SingletonId;
        CashEnabled = cashEnabled;
        PayHereEnabled = payHereEnabled;
    }

    public int Id { get; private set; }

    public bool CashEnabled { get; private set; }

    public bool PayHereEnabled { get; private set; }

    /// <summary>Maximum booking value (LKR) allowed for cash payment.</summary>
    public decimal CashLimitPerBooking { get; private set; } = 25000m;

    public DateTime UpdatedAt { get; private set; }

    public string? UpdatedBy { get; private set; }

    public void Update(bool cashEnabled, bool payHereEnabled, decimal cashLimit, string updatedBy, DateTime utcNow)
    {
        if (!cashEnabled && !payHereEnabled)
        {
            throw new DomainException("settings.no_method", "At least one payment method must stay on.");
        }

        CashEnabled = cashEnabled;
        PayHereEnabled = payHereEnabled;
        CashLimitPerBooking = cashLimit;
        UpdatedBy = updatedBy;
        UpdatedAt = utcNow;
    }
}
