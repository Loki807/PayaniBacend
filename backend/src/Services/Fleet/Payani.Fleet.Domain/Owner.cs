using Payani.BuildingBlocks.Domain;

namespace Payani.Fleet.Domain;

/// <summary>A person or company that owns buses or vans and sells seats or hires on Payani.</summary>
public sealed class Owner : Reviewable
{
    private Owner()
    {
        BusinessName = string.Empty;
        ContactName = string.Empty;
        PhoneNumber = string.Empty;
        NicNumber = string.Empty;
        Address = string.Empty;
        City = string.Empty;
    }

    private Owner(Guid id, Guid userId, OwnerType type, string businessName, string contactName, string phoneNumber, string nicNumber, string address, string city)
        : base(id)
    {
        UserId = userId;
        OwnerType = type;
        BusinessName = businessName;
        ContactName = contactName;
        PhoneNumber = phoneNumber;
        NicNumber = nicNumber;
        Address = address;
        City = city;
    }

    /// <summary>Identity user who manages this owner account.</summary>
    public Guid UserId { get; private set; }

    public OwnerType OwnerType { get; private set; }

    /// <summary>Trading name shown to customers, for example "Yarl Express".</summary>
    public string BusinessName { get; private set; }

    public string ContactName { get; private set; }

    public string PhoneNumber { get; private set; }

    public string? Email { get; private set; }

    public string NicNumber { get; private set; }

    public string? BusinessRegistrationNumber { get; private set; }

    public string Address { get; private set; }

    public string City { get; private set; }

    /// <summary>Where weekly payouts are sent.</summary>
    public BankAccount? BankAccount { get; private set; }

    public static Owner Register(Guid userId, OwnerType type, string businessName, string contactName, string phoneNumber, string nicNumber, string address, string city) =>
        new(Guid.NewGuid(), userId, type, Required(businessName, "business name"), Required(contactName, "contact name"), Required(phoneNumber, "phone number"), Required(nicNumber, "NIC").ToUpperInvariant(), Required(address, "address"), Required(city, "city"));

    public void UpdateDetails(string businessName, string contactName, string? email, string? businessRegistrationNumber, string address, string city)
    {
        BusinessName = Required(businessName, "business name");
        ContactName = Required(contactName, "contact name");
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();
        BusinessRegistrationNumber = string.IsNullOrWhiteSpace(businessRegistrationNumber) ? null : businessRegistrationNumber.Trim();
        Address = Required(address, "address");
        City = Required(city, "city");
        ResubmitForReview();
    }

    public void SetBankAccount(BankAccount account) => BankAccount = account ?? throw new ArgumentNullException(nameof(account));

    private static string Required(string value, string field) =>
        string.IsNullOrWhiteSpace(value) ? throw new DomainException("owner.field_required", $"The owner's {field} is required.") : value.Trim();
}

/// <summary>Owner's bank account for payouts (owned value, stored in the Owners table).</summary>
public sealed record BankAccount(string BankName, string BranchName, string AccountName, string AccountNumber);
