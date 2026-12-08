namespace Payani.BuildingBlocks.Application.Abstractions;

/// <summary>The caller of the current request, read from the validated JWT.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Identity user id (the JWT "sub" claim).</summary>
    Guid? UserId { get; }

    string? PhoneNumber { get; }

    /// <summary>Fleet owner id, present for Owner and Driver users.</summary>
    Guid? OwnerId { get; }

    Guid? DriverId { get; }

    string LanguageCode { get; }

    IReadOnlyCollection<string> Roles { get; }

    bool IsInRole(string role);

    bool IsAdmin { get; }

    /// <summary>The user id, or throws when the request is anonymous.</summary>
    Guid RequireUserId();
}
