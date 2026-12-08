using Payani.BuildingBlocks.Application.Abstractions;

namespace Payani.DbMigrator;

/// <summary>The audit user for rows the migrator writes ("system").</summary>
internal sealed class SystemUser : ICurrentUser
{
    public bool IsAuthenticated => false;

    public Guid? UserId => null;

    public string? PhoneNumber => null;

    public Guid? OwnerId => null;

    public Guid? DriverId => null;

    public string LanguageCode => "en";

    public IReadOnlyCollection<string> Roles => [];

    public bool IsAdmin => false;

    public bool IsInRole(string role) => false;

    public Guid RequireUserId() => throw new InvalidOperationException("The database migrator has no signed-in user.");
}
