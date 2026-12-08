namespace Payani.Identity.Domain.Users;

/// <summary>One role held by a user. A user can hold several (for example Owner and Driver).</summary>
public sealed class UserRole
{
    private UserRole()
    {
        Role = string.Empty;
    }

    internal UserRole(Guid userId, string role, DateTime assignedAtUtc, string? assignedBy)
    {
        UserId = userId;
        Role = role;
        AssignedAt = assignedAtUtc;
        AssignedBy = assignedBy;
    }

    public Guid UserId { get; private set; }

    public string Role { get; private set; }

    public DateTime AssignedAt { get; private set; }

    public string? AssignedBy { get; private set; }
}
