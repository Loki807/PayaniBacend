namespace Payani.BuildingBlocks.Contracts.Security;

/// <summary>Custom JWT claim names. Standard ones (sub, role, phone_number) come from the JWT spec.</summary>
public static class PayaniClaimTypes
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string PhoneNumber = "phone_number";
    public const string Name = "name";

    /// <summary>Fleet owner id (FleetDb) for users with the Owner or Driver role; used for ownership checks.</summary>
    public const string OwnerId = "owner_id";

    /// <summary>Driver id (FleetDb) for users with the Driver role.</summary>
    public const string DriverId = "driver_id";

    /// <summary>Preferred language: en, ta or si.</summary>
    public const string Language = "lang";
}
