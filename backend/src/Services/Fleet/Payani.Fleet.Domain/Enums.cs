namespace Payani.Fleet.Domain;

/// <summary>Where an owner, vehicle or driver is in the admin approval process.</summary>
public enum ReviewStatus
{
    PendingReview = 1,
    Approved = 2,
    Rejected = 3,
    Suspended = 4,
}

public enum OwnerType
{
    Individual = 1,
    Company = 2,
}

public enum DocumentSubject
{
    Owner = 1,
    Vehicle = 2,
    Driver = 3,
}

public enum DocumentType
{
    NationalIdentityCard = 1,
    BusinessRegistration = 2,
    VehicleRegistration = 3,
    RoutePermit = 4,
    Insurance = 5,
    RevenueLicence = 6,
    DrivingLicence = 7,
    VehiclePhoto = 8,
    Other = 99,
}

public enum DocumentStatus
{
    Pending = 1,
    Accepted = 2,
    Rejected = 3,
}
