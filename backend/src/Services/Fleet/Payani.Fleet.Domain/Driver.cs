using Payani.BuildingBlocks.Domain;

namespace Payani.Fleet.Domain;

/// <summary>A driver who works for an owner. Drivers use the driver app once linked to their Payani user.</summary>
public sealed class Driver : Reviewable
{
    private Driver()
    {
        FullName = string.Empty;
        PhoneNumber = string.Empty;
        NicNumber = string.Empty;
        LicenceNumber = string.Empty;
    }

    private Driver(Guid id, Guid ownerId, string fullName, string phoneNumber, string nicNumber, string licenceNumber, DateOnly licenceExpiresOn)
        : base(id)
    {
        OwnerId = ownerId;
        FullName = fullName;
        PhoneNumber = phoneNumber;
        NicNumber = nicNumber;
        LicenceNumber = licenceNumber;
        LicenceExpiresOn = licenceExpiresOn;
    }

    public Guid OwnerId { get; private set; }

    /// <summary>Identity user id, set when the driver first signs in to the driver app with this phone number.</summary>
    public Guid? UserId { get; private set; }

    public string FullName { get; private set; }

    public string PhoneNumber { get; private set; }

    public string NicNumber { get; private set; }

    public string LicenceNumber { get; private set; }

    public DateOnly LicenceExpiresOn { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static Driver Register(Guid ownerId, string fullName, string phoneNumber, string nicNumber, string licenceNumber, DateOnly licenceExpiresOn, DateOnly today)
    {
        if (licenceExpiresOn <= today)
        {
            throw new DomainException("driver.licence_expired", "The driving licence has expired.");
        }

        return new Driver(Guid.NewGuid(), ownerId, fullName.Trim(), phoneNumber.Trim(), nicNumber.Trim().ToUpperInvariant(), licenceNumber.Trim().ToUpperInvariant(), licenceExpiresOn);
    }

    public void LinkUser(Guid userId) => UserId = userId;

    public void RenewLicence(string licenceNumber, DateOnly expiresOn)
    {
        LicenceNumber = licenceNumber.Trim().ToUpperInvariant();
        LicenceExpiresOn = expiresOn;
        ResubmitForReview();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
