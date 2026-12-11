using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Notification.Domain;

/// <summary>
/// A phone number campaigns can reach, with what the person is to Payani (customer, owner, driver) and their
/// language. Built from Identity and Fleet events (UserRegistered, OwnerApproved, DriverApproved) so Notification
/// Service never reads their databases. One row per phone number.
/// </summary>
public sealed class AudienceMember : Entity
{
    private AudienceMember()
    {
    }

    public AudienceMember(string phoneNumber, DateTime utcNow)
        : base(Guid.NewGuid())
    {
        PhoneNumber = phoneNumber;
        Language = Language.Tamil;
        CreatedAt = utcNow;
        UpdatedAt = utcNow;
    }

    /// <summary>E.164, for example +94771234567.</summary>
    public string PhoneNumber { get; private set; } = string.Empty;

    public Guid? UserId { get; private set; }

    /// <summary>The fleet owner id, for owners (payout messages are addressed by owner).</summary>
    public Guid? OwnerId { get; private set; }

    public Language Language { get; private set; }

    public bool IsCustomer { get; private set; }

    public bool IsOwner { get; private set; }

    public bool IsDriver { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime UpdatedAt { get; private set; }

    public void MarkCustomer(Guid userId, Language language, DateTime utcNow)
    {
        UserId = userId;
        IsCustomer = true;
        Language = language;
        UpdatedAt = utcNow;
    }

    public void MarkOwner(Guid userId, Guid ownerId, DateTime utcNow)
    {
        UserId = userId;
        OwnerId = ownerId;
        IsOwner = true;
        UpdatedAt = utcNow;
    }

    public void MarkDriver(DateTime utcNow)
    {
        IsDriver = true;
        UpdatedAt = utcNow;
    }

    public void UseLanguage(Language language, DateTime utcNow)
    {
        Language = language;
        UpdatedAt = utcNow;
    }
}
