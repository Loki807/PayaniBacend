using Payani.BuildingBlocks.Contracts.Common;

namespace Payani.Trip.Domain;

/// <summary>
/// Local copy of an approved owner (from Fleet's OwnerApproved and OwnerSuspended events). Trip Service shows the
/// operator name in search results and stops selling a suspended operator's trips without calling Fleet.
/// </summary>
public sealed class Operator
{
    private Operator()
    {
        BusinessName = string.Empty;
    }

    public Operator(Guid ownerId, string businessName, DateTime utcNow)
    {
        OwnerId = ownerId;
        BusinessName = businessName;
        IsActive = true;
        UpdatedAt = utcNow;
    }

    public Guid OwnerId { get; private set; }

    public string BusinessName { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public void Approve(string businessName, DateTime utcNow) => (BusinessName, IsActive, UpdatedAt) = (businessName, true, utcNow);

    public void Suspend(DateTime utcNow) => (IsActive, UpdatedAt) = (false, utcNow);
}

/// <summary>Local copy of an approved vehicle (VehicleApproved, VehicleSuspended): owners can only schedule these.</summary>
public sealed class FleetVehicle
{
    private FleetVehicle()
    {
        RegistrationNumber = string.Empty;
    }

    public FleetVehicle(Guid vehicleId, Guid ownerId, string registrationNumber, VehicleType vehicleType, int seatCount, bool hasAirConditioning, DateTime utcNow)
    {
        VehicleId = vehicleId;
        OwnerId = ownerId;
        RegistrationNumber = registrationNumber;
        Approve(registrationNumber, vehicleType, seatCount, hasAirConditioning, utcNow);
    }

    public Guid VehicleId { get; private set; }

    public Guid OwnerId { get; private set; }

    public string RegistrationNumber { get; private set; }

    public VehicleType VehicleType { get; private set; }

    public int SeatCount { get; private set; }

    public bool HasAirConditioning { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public void Approve(string registrationNumber, VehicleType vehicleType, int seatCount, bool hasAirConditioning, DateTime utcNow)
    {
        RegistrationNumber = registrationNumber;
        VehicleType = vehicleType;
        SeatCount = seatCount;
        HasAirConditioning = hasAirConditioning;
        IsActive = true;
        UpdatedAt = utcNow;
    }

    public void Suspend(DateTime utcNow) => (IsActive, UpdatedAt) = (false, utcNow);
}

/// <summary>Local copy of an approved driver (DriverApproved), so owners can assign drivers to trips.</summary>
public sealed class FleetDriver
{
    private FleetDriver()
    {
        FullName = string.Empty;
        PhoneNumber = string.Empty;
    }

    public FleetDriver(Guid driverId, Guid ownerId, string fullName, string phoneNumber, DateTime utcNow)
    {
        DriverId = driverId;
        OwnerId = ownerId;
        FullName = fullName;
        PhoneNumber = phoneNumber;
        UpdatedAt = utcNow;
    }

    public Guid DriverId { get; private set; }

    public Guid OwnerId { get; private set; }

    public string FullName { get; private set; }

    public string PhoneNumber { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public void Update(string fullName, string phoneNumber, DateTime utcNow) => (FullName, PhoneNumber, UpdatedAt) = (fullName, phoneNumber, utcNow);
}
