using Payani.BuildingBlocks.Contracts.Security;
using Payani.BuildingBlocks.Domain;

namespace Payani.Identity.Domain.Users;

/// <summary>
/// A person who signs in with their phone number: customer, owner, driver or admin. Roles decide what they can do.
/// </summary>
public sealed class User : AggregateRoot
{
    public const int MaxSavedPassengers = 10;

    private readonly List<UserRole> _roles = [];
    private readonly List<SavedPassenger> _savedPassengers = [];

    private User()
    {
        PhoneNumber = string.Empty;
        LanguageCode = "en";
    }

    private User(Guid id, string phoneNumber, string languageCode)
        : base(id)
    {
        PhoneNumber = phoneNumber;
        LanguageCode = languageCode;
        Status = UserStatus.Active;
    }

    /// <summary>E.164 phone number, unique. This is the login.</summary>
    public string PhoneNumber { get; private set; }

    public string? FullName { get; private set; }

    public string? Email { get; private set; }

    /// <summary>en, ta or si.</summary>
    public string LanguageCode { get; private set; }

    public UserStatus Status { get; private set; }

    public string? BlockedReason { get; private set; }

    /// <summary>Fleet owner id when this user owns vehicles (set when Fleet approves the owner).</summary>
    public Guid? OwnerId { get; private set; }

    /// <summary>Fleet driver id when this user drives for an owner.</summary>
    public Guid? DriverId { get; private set; }

    public DateTime? LastLoginAt { get; private set; }

    public IReadOnlyCollection<UserRole> Roles => _roles.AsReadOnly();

    public IReadOnlyCollection<SavedPassenger> SavedPassengers => _savedPassengers.AsReadOnly();

    public bool IsBlocked => Status == UserStatus.Blocked;

    /// <summary>Creates a customer account on the first successful OTP login.</summary>
    public static User Register(string phoneNumber, string languageCode, DateTime utcNow, string? fullName = null) =>
        Register(Guid.NewGuid(), phoneNumber, languageCode, utcNow, fullName);

    public static User Register(Guid id, string phoneNumber, string languageCode, DateTime utcNow, string? fullName = null)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber) || !phoneNumber.StartsWith('+'))
        {
            throw new DomainException("user.phone_invalid", "Phone number must be in international form, for example +94771234567.");
        }

        var user = new User(id, phoneNumber, NormalizeLanguage(languageCode));
        if (!string.IsNullOrWhiteSpace(fullName))
        {
            user.FullName = fullName.Trim();
        }

        user._roles.Add(new UserRole(id, PayaniRoles.Customer, utcNow, null));
        user.Raise(new UserRegisteredDomainEvent(id, phoneNumber, utcNow));
        return user;
    }

    public bool HasRole(string role) => _roles.Any(existing => existing.Role == role);

    public IReadOnlyList<string> RoleNames => _roles.Select(role => role.Role).OrderBy(role => role, StringComparer.Ordinal).ToArray();

    public void UpdateProfile(string? fullName, string? email, string languageCode)
    {
        FullName = string.IsNullOrWhiteSpace(fullName) ? null : fullName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        LanguageCode = NormalizeLanguage(languageCode);
    }

    public void RecordLogin(DateTime utcNow) => LastLoginAt = utcNow;

    public void AssignRole(string role, DateTime utcNow, string? assignedBy)
    {
        if (!PayaniRoles.All.Contains(role))
        {
            throw new DomainException("user.role_unknown", $"Unknown role '{role}'.");
        }

        if (!HasRole(role))
        {
            _roles.Add(new UserRole(Id, role, utcNow, assignedBy));
        }
    }

    public void RemoveRole(string role)
    {
        if (role == PayaniRoles.Customer)
        {
            throw new DomainException("user.role_customer_required", "Every user keeps the Customer role.");
        }

        _roles.RemoveAll(existing => existing.Role == role);
    }

    /// <summary>Replaces the admin roles (SuperAdmin, Operations, Finance, Support), keeping the others.</summary>
    public void SetAdminRoles(IReadOnlyCollection<string> adminRoles, DateTime utcNow, string? assignedBy)
    {
        ArgumentNullException.ThrowIfNull(adminRoles);
        var invalid = adminRoles.Where(role => !PayaniRoles.AdminRoles.Contains(role)).ToArray();
        if (invalid.Length > 0)
        {
            throw new DomainException("user.role_not_admin", $"Not admin roles: {string.Join(", ", invalid)}.");
        }

        _roles.RemoveAll(existing => PayaniRoles.AdminRoles.Contains(existing.Role) && !adminRoles.Contains(existing.Role));
        foreach (var role in adminRoles)
        {
            AssignRole(role, utcNow, assignedBy);
        }
    }

    /// <summary>Called when Fleet approves this user as an owner.</summary>
    public void LinkOwner(Guid ownerId, DateTime utcNow)
    {
        OwnerId = ownerId;
        AssignRole(PayaniRoles.Owner, utcNow, "fleet");
    }

    /// <summary>Called when an owner adds this user as one of their drivers.</summary>
    public void LinkDriver(Guid driverId, Guid ownerId, DateTime utcNow)
    {
        DriverId = driverId;
        OwnerId ??= ownerId;
        AssignRole(PayaniRoles.Driver, utcNow, "fleet");
    }

    public void Block(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("user.block_reason_required", "Give a reason for blocking the user.");
        }

        Status = UserStatus.Blocked;
        BlockedReason = reason.Trim();
    }

    public void Unblock()
    {
        Status = UserStatus.Active;
        BlockedReason = null;
    }

    public SavedPassenger AddPassenger(PassengerDetails details, bool makeDefault)
    {
        if (_savedPassengers.Count(passenger => !passenger.IsDeleted) >= MaxSavedPassengers)
        {
            throw new DomainException("passenger.limit", $"You can save up to {MaxSavedPassengers} passengers.");
        }

        var passenger = new SavedPassenger(Guid.NewGuid(), Id, details);
        _savedPassengers.Add(passenger);
        if (makeDefault || _savedPassengers.Count(existing => !existing.IsDeleted) == 1)
        {
            SetDefaultPassenger(passenger.Id);
        }

        return passenger;
    }

    public SavedPassenger UpdatePassenger(Guid passengerId, PassengerDetails details, bool makeDefault)
    {
        var passenger = FindPassenger(passengerId);
        passenger.Apply(details);
        if (makeDefault)
        {
            SetDefaultPassenger(passengerId);
        }

        return passenger;
    }

    /// <summary>Returns the passenger so the caller can remove it (soft delete) through the DbContext.</summary>
    public SavedPassenger RemovePassenger(Guid passengerId)
    {
        var passenger = FindPassenger(passengerId);
        _savedPassengers.Remove(passenger);
        return passenger;
    }

    private void SetDefaultPassenger(Guid passengerId)
    {
        foreach (var passenger in _savedPassengers)
        {
            passenger.IsDefault = passenger.Id == passengerId;
        }
    }

    private SavedPassenger FindPassenger(Guid passengerId) =>
        _savedPassengers.SingleOrDefault(passenger => passenger.Id == passengerId)
        ?? throw new DomainException("passenger.not_found", "Saved passenger was not found.");

    private static string NormalizeLanguage(string? languageCode) => languageCode?.Trim().ToLowerInvariant() switch
    {
        "ta" => "ta",
        "si" => "si",
        _ => "en",
    };
}

public sealed record UserRegisteredDomainEvent(Guid UserId, string PhoneNumber, DateTime OccurredAtUtc) : IDomainEvent;
