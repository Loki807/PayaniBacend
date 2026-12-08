namespace Payani.BuildingBlocks.Contracts.Security;

/// <summary>Role names carried in the JWT "role" claim.</summary>
public static class PayaniRoles
{
    public const string Customer = "Customer";
    public const string Owner = "Owner";
    public const string Driver = "Driver";
    public const string SuperAdmin = "SuperAdmin";
    public const string Operations = "Operations";
    public const string Finance = "Finance";
    public const string Support = "Support";

    public static readonly IReadOnlyList<string> AdminRoles = [SuperAdmin, Operations, Finance, Support];

    public static readonly IReadOnlyList<string> All = [Customer, Owner, Driver, .. AdminRoles];
}
