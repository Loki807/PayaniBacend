using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>
/// Admin rule that changes seat prices, for example +15% over Christmas on Jaffna routes.
/// The highest-priority matching rule is applied when trips are generated.
/// </summary>
public sealed class PricingRule : AggregateRoot
{
    private PricingRule()
    {
        Name = string.Empty;
    }

    public PricingRule(Guid id, string name, PriceAdjustmentType adjustmentType, decimal value, DateOnly validFrom, DateOnly validTo, int priority, Guid? routeId = null, TripType? tripType = null, DaysOfWeek days = DaysOfWeek.Daily)
        : base(id)
    {
        if (validTo < validFrom)
        {
            throw new DomainException("pricing.dates", "The end date must be on or after the start date.");
        }

        if (adjustmentType == PriceAdjustmentType.Percent && value is < -90 or > 200)
        {
            throw new DomainException("pricing.percent", "A percentage change must be between -90% and +200%.");
        }

        Name = name.Trim();
        AdjustmentType = adjustmentType;
        Value = value;
        ValidFrom = validFrom;
        ValidTo = validTo;
        Priority = priority;
        RouteId = routeId;
        TripType = tripType;
        Days = days;
        IsActive = true;
    }

    public string Name { get; private set; }

    public Guid? RouteId { get; private set; }

    public TripType? TripType { get; private set; }

    public DaysOfWeek Days { get; private set; }

    public DateOnly ValidFrom { get; private set; }

    public DateOnly ValidTo { get; private set; }

    public PriceAdjustmentType AdjustmentType { get; private set; }

    /// <summary>Percent (for example 15 for +15%) or an amount in LKR (negative for a discount).</summary>
    public decimal Value { get; private set; }

    public int Priority { get; private set; }

    public bool IsActive { get; private set; }

    public bool Matches(Guid routeId, TripType tripType, DateOnly serviceDate) =>
        IsActive
        && serviceDate >= ValidFrom && serviceDate <= ValidTo
        && (RouteId is null || RouteId == routeId)
        && (TripType is null || TripType == tripType)
        && Days.Includes(serviceDate.DayOfWeek);

    public decimal Apply(decimal basePrice)
    {
        var adjusted = AdjustmentType == PriceAdjustmentType.Percent ? basePrice * (1 + (Value / 100m)) : basePrice + Value;
        return decimal.Round(Math.Max(adjusted, 1m), 0, MidpointRounding.AwayFromZero);
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>Payani's booking fee per seat, by trip type, from a given date (admin can change it).</summary>
public sealed class BookingFeeRule : AggregateRoot
{
    private BookingFeeRule()
    {
    }

    public BookingFeeRule(Guid id, TripType? tripType, decimal feePerSeat, DateOnly effectiveFrom)
        : base(id)
    {
        if (feePerSeat < 0)
        {
            throw new DomainException("fee.negative", "The booking fee cannot be negative.");
        }

        TripType = tripType;
        FeePerSeat = feePerSeat;
        EffectiveFrom = effectiveFrom;
    }

    /// <summary>Null applies to every trip type without its own rule.</summary>
    public TripType? TripType { get; private set; }

    public decimal FeePerSeat { get; private set; }

    public DateOnly EffectiveFrom { get; private set; }
}

/// <summary>Fixed price for an airport transfer between an airport and a destination zone, per vehicle type.</summary>
public sealed class TransferRate : AggregateRoot
{
    private TransferRate()
    {
        Destination = string.Empty;
    }

    public TransferRate(Guid id, Guid ownerId, Guid airportStopId, Guid? destinationStopId, string destination, VehicleType vehicleType, int maxPassengers, decimal price, bool hasAirConditioning)
        : base(id)
    {
        if (price <= 0 || maxPassengers < 1)
        {
            throw new DomainException("transfer.values", "Price and passenger capacity must be positive.");
        }

        OwnerId = ownerId;
        AirportStopId = airportStopId;
        DestinationStopId = destinationStopId;
        Destination = destination.Trim();
        VehicleType = vehicleType;
        MaxPassengers = maxPassengers;
        Price = price;
        HasAirConditioning = hasAirConditioning;
        IsActive = true;
    }

    public Guid OwnerId { get; private set; }

    public Guid AirportStopId { get; private set; }

    public Guid? DestinationStopId { get; private set; }

    /// <summary>Zone description, for example "Jaffna town (within 5 km)".</summary>
    public string Destination { get; private set; }

    public VehicleType VehicleType { get; private set; }

    public int MaxPassengers { get; private set; }

    /// <summary>One-way price in LKR, either direction.</summary>
    public decimal Price { get; private set; }

    public bool HasAirConditioning { get; private set; }

    public bool IsActive { get; private set; }

    public void ChangePrice(decimal price) => Price = price > 0 ? price : throw new DomainException("transfer.values", "Price must be positive.");

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
