using Payani.BuildingBlocks.Domain;

namespace Payani.Trip.Domain;

/// <summary>A town, bus stand or airport that routes pass through. Customers search from one stop to another.</summary>
public sealed class Stop : AggregateRoot
{
    private readonly List<PickupPoint> _pickupPoints = [];

    private Stop()
    {
        Code = string.Empty;
        NameEn = string.Empty;
        NameTa = string.Empty;
        NameSi = string.Empty;
        District = string.Empty;
    }

    public Stop(Guid id, string code, LocalizedName name, string district, StopType type, decimal latitude, decimal longitude, string? airportCode = null)
        : base(id)
    {
        Code = code.Trim().ToUpperInvariant();
        (NameEn, NameTa, NameSi) = (name.En, name.Ta, name.Si);
        District = district;
        StopType = type;
        Latitude = latitude;
        Longitude = longitude;
        AirportCode = airportCode;
        IsActive = true;
    }

    /// <summary>Short unique code, for example JAF or CMB.</summary>
    public string Code { get; private set; }

    public string NameEn { get; private set; }

    public string NameTa { get; private set; }

    public string NameSi { get; private set; }

    public LocalizedName Name => new(NameEn, NameTa, NameSi);

    public string District { get; private set; }

    public StopType StopType { get; private set; }

    public decimal Latitude { get; private set; }

    public decimal Longitude { get; private set; }

    /// <summary>IATA code for airports: CMB (BIA, Katunayake) or JAF (Palaly).</summary>
    public string? AirportCode { get; private set; }

    public bool IsActive { get; private set; }

    public IReadOnlyCollection<PickupPoint> PickupPoints => _pickupPoints.AsReadOnly();

    public PickupPoint AddPickupPoint(LocalizedName name, string? landmark, decimal latitude, decimal longitude)
    {
        var point = new PickupPoint(Guid.NewGuid(), Id, name, landmark, latitude, longitude, _pickupPoints.Count + 1);
        _pickupPoints.Add(point);
        return point;
    }

    public void Rename(LocalizedName name) => (NameEn, NameTa, NameSi) = (name.En, name.Ta, name.Si);

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

/// <summary>A precise place inside a stop where passengers board or leave, for example "Jaffna Central Bus Stand".</summary>
public sealed class PickupPoint : AuditableEntity
{
    private PickupPoint()
    {
        NameEn = string.Empty;
        NameTa = string.Empty;
        NameSi = string.Empty;
    }

    internal PickupPoint(Guid id, Guid stopId, LocalizedName name, string? landmark, decimal latitude, decimal longitude, int sortOrder)
        : base(id)
    {
        StopId = stopId;
        (NameEn, NameTa, NameSi) = (name.En, name.Ta, name.Si);
        Landmark = landmark;
        Latitude = latitude;
        Longitude = longitude;
        SortOrder = sortOrder;
        IsActive = true;
    }

    public Guid StopId { get; private set; }

    public string NameEn { get; private set; }

    public string NameTa { get; private set; }

    public string NameSi { get; private set; }

    public LocalizedName Name => new(NameEn, NameTa, NameSi);

    public string? Landmark { get; private set; }

    public decimal Latitude { get; private set; }

    public decimal Longitude { get; private set; }

    public int SortOrder { get; private set; }

    public bool IsActive { get; private set; }
}
