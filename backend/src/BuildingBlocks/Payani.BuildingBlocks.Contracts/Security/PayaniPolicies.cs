namespace Payani.BuildingBlocks.Contracts.Security;

/// <summary>Authorization policy names shared by the gateway and every service.</summary>
public static class PayaniPolicies
{
    public const string Authenticated = "authenticated";
    public const string Customer = "customer";
    public const string Owner = "owner";
    public const string Driver = "driver";

    /// <summary>Owner or one of their drivers (fleet side of the platform).</summary>
    public const string Fleet = "fleet";

    /// <summary>Any admin role.</summary>
    public const string Admin = "admin";
    public const string SuperAdmin = "super-admin";
    public const string Operations = "operations";
    public const string Finance = "finance";
    public const string Support = "support";
}
