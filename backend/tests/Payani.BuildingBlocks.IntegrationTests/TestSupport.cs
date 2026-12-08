using Payani.BuildingBlocks.Application.Abstractions;

namespace Payani.BuildingBlocks.IntegrationTests;

internal sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

internal sealed class FixedCurrentUser(Guid userId) : ICurrentUser
{
    public bool IsAuthenticated => true;

    public Guid? UserId => userId;

    public string? PhoneNumber => "+94771234567";

    public Guid? OwnerId => null;

    public Guid? DriverId => null;

    public string LanguageCode => "en";

    public IReadOnlyCollection<string> Roles => ["SuperAdmin"];

    public bool IsAdmin => true;

    public bool IsInRole(string role) => Roles.Contains(role);

    public Guid RequireUserId() => userId;
}
