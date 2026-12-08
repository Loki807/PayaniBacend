using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Fleet.Domain;

/// <summary>A bus, van or car. It can run trips only after an admin approves it.</summary>
public sealed class Vehicle : Reviewable
{
    private Vehicle()
    {
        RegistrationNumber = string.Empty;
        Make = string.Empty;
        Model = string.Empty;
    }

    private Vehicle(Guid id, Guid ownerId, string registrationNumber, VehicleType type, string make, string model, int year, int seatCount, bool hasAc)
        : base(id)
    {
        OwnerId = ownerId;
        RegistrationNumber = registrationNumber;
        VehicleType = type;
        Make = make;
        Model = model;
        YearOfManufacture = year;
        SeatCount = seatCount;
        HasAirConditioning = hasAc;
    }

    public Guid OwnerId { get; private set; }

    /// <summary>Sri Lankan number plate, for example NP ND-1234. Unique.</summary>
    public string RegistrationNumber { get; private set; }

    public VehicleType VehicleType { get; private set; }

    public string Make { get; private set; }

    public string Model { get; private set; }

    public int YearOfManufacture { get; private set; }

    /// <summary>Passenger seats (driver excluded).</summary>
    public int SeatCount { get; private set; }

    public bool HasAirConditioning { get; private set; }

    /// <summary>Comma-separated extras, for example "wifi,usb-charging,reclining-seats".</summary>
    public string? Features { get; private set; }

    public string? RoutePermitNumber { get; private set; }

    /// <summary>Default seat layout in Trip Service, if the owner picked one.</summary>
    public Guid? DefaultSeatLayoutId { get; private set; }

    public static Vehicle Register(Guid ownerId, string registrationNumber, VehicleType type, string make, string model, int year, int seatCount, bool hasAc)
    {
        Validate(seatCount, year);
        return new Vehicle(Guid.NewGuid(), ownerId, NormalizePlate(registrationNumber), type, make.Trim(), model.Trim(), year, seatCount, hasAc);
    }

    public void Update(string make, string model, int year, int seatCount, bool hasAc, string? features, string? routePermitNumber, Guid? defaultSeatLayoutId)
    {
        Validate(seatCount, year);
        Make = make.Trim();
        Model = model.Trim();
        YearOfManufacture = year;
        SeatCount = seatCount;
        HasAirConditioning = hasAc;
        Features = string.IsNullOrWhiteSpace(features) ? null : features.Trim();
        RoutePermitNumber = string.IsNullOrWhiteSpace(routePermitNumber) ? null : routePermitNumber.Trim();
        DefaultSeatLayoutId = defaultSeatLayoutId;
        ResubmitForReview();
    }

    public static string NormalizePlate(string registrationNumber)
    {
        if (string.IsNullOrWhiteSpace(registrationNumber))
        {
            throw new DomainException("vehicle.plate_required", "Registration number is required.");
        }

        return string.Join(' ', registrationNumber.Trim().ToUpperInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static void Validate(int seatCount, int year)
    {
        if (seatCount is < 1 or > 80)
        {
            throw new DomainException("vehicle.seats", "Seat count must be between 1 and 80.");
        }

        if (year < 1970 || year > DateTime.UtcNow.Year + 1)
        {
            throw new DomainException("vehicle.year", "Year of manufacture is not valid.");
        }
    }
}
