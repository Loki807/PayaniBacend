using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>
/// How much is refunded when a customer cancels, by hours before departure. For example: 24 h or more = 90%,
/// 6-24 h = 50%, less than 6 h = nothing.
/// </summary>
public sealed class CancellationPolicy : AggregateRoot
{
    private readonly List<CancellationPolicyRule> _rules = [];

    private CancellationPolicy()
    {
        Name = string.Empty;
    }

    public CancellationPolicy(Guid id, string name, TripType? tripType, bool isDefault)
        : base(id)
    {
        Name = name.Trim();
        TripType = tripType;
        IsDefault = isDefault;
    }

    public string Name { get; private set; }

    /// <summary>Null applies to every trip type.</summary>
    public TripType? TripType { get; private set; }

    public bool IsDefault { get; private set; }

    public IReadOnlyCollection<CancellationPolicyRule> Rules => _rules.OrderByDescending(rule => rule.MinHoursBeforeDeparture).ToList().AsReadOnly();

    public void MakeDefault(bool isDefault) => IsDefault = isDefault;

    public void AddRule(int minHoursBeforeDeparture, decimal refundPercent)
    {
        if (minHoursBeforeDeparture < 0 || refundPercent is < 0 or > 100)
        {
            throw new DomainException("policy.rule", "Hours must be 0 or more and refund between 0% and 100%.");
        }

        if (_rules.Any(rule => rule.MinHoursBeforeDeparture == minHoursBeforeDeparture))
        {
            throw new DomainException("policy.duplicate", "There is already a rule for that many hours.");
        }

        _rules.Add(new CancellationPolicyRule(Id, minHoursBeforeDeparture, refundPercent));
    }

    /// <summary>Refund percentage for a cancellation <paramref name="hoursBeforeDeparture"/> hours before departure.</summary>
    public decimal RefundPercentFor(double hoursBeforeDeparture) =>
        Rules.FirstOrDefault(rule => hoursBeforeDeparture >= rule.MinHoursBeforeDeparture)?.RefundPercent ?? 0m;
}

public sealed class CancellationPolicyRule
{
    private CancellationPolicyRule()
    {
    }

    internal CancellationPolicyRule(Guid policyId, int minHoursBeforeDeparture, decimal refundPercent)
    {
        PolicyId = policyId;
        MinHoursBeforeDeparture = minHoursBeforeDeparture;
        RefundPercent = refundPercent;
    }

    public Guid PolicyId { get; private set; }

    public int MinHoursBeforeDeparture { get; private set; }

    public decimal RefundPercent { get; private set; }
}
