using Payani.BuildingBlocks.Domain;

namespace Payani.Identity.Domain.Users;

/// <summary>
/// A person the user often books for (themselves, a parent, a child). Diaspora users save family members in
/// Sri Lanka here: the passenger's name and phone are separate from the payer's.
/// </summary>
public sealed class SavedPassenger : AuditableEntity
{
    private SavedPassenger()
    {
        FullName = string.Empty;
        PhoneNumber = string.Empty;
    }

    internal SavedPassenger(Guid id, Guid userId, PassengerDetails details)
        : base(id)
    {
        UserId = userId;
        FullName = string.Empty;
        PhoneNumber = string.Empty;
        Apply(details);
    }

    public Guid UserId { get; private set; }

    public string FullName { get; private set; }

    public string PhoneNumber { get; private set; }

    public Gender Gender { get; private set; }

    /// <summary>NIC or passport number, optional.</summary>
    public string? IdentityNumber { get; private set; }

    public bool IsDefault { get; internal set; }

    internal void Apply(PassengerDetails details)
    {
        ArgumentNullException.ThrowIfNull(details);
        if (string.IsNullOrWhiteSpace(details.FullName))
        {
            throw new DomainException("passenger.name_required", "Passenger name is required.");
        }

        FullName = details.FullName.Trim();
        PhoneNumber = details.PhoneNumber.Trim();
        Gender = details.Gender;
        IdentityNumber = string.IsNullOrWhiteSpace(details.IdentityNumber) ? null : details.IdentityNumber.Trim().ToUpperInvariant();
    }
}

public sealed record PassengerDetails(string FullName, string PhoneNumber, Gender Gender = Gender.Unspecified, string? IdentityNumber = null);
