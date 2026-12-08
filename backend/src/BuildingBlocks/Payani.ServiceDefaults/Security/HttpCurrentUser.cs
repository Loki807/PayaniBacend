using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Security;

namespace Payani.ServiceDefaults.Security;

/// <summary>Reads the caller from the validated JWT on the current HTTP request.</summary>
public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public Guid? UserId => ReadGuid(PayaniClaimTypes.Subject);

    public string? PhoneNumber => Principal?.FindFirstValue(PayaniClaimTypes.PhoneNumber);

    public Guid? OwnerId => ReadGuid(PayaniClaimTypes.OwnerId);

    public Guid? DriverId => ReadGuid(PayaniClaimTypes.DriverId);

    public string LanguageCode => Principal?.FindFirstValue(PayaniClaimTypes.Language) ?? "en";

    public IReadOnlyCollection<string> Roles =>
        Principal?.FindAll(PayaniClaimTypes.Role).Select(claim => claim.Value).ToArray() ?? [];

    public bool IsAdmin => PayaniRoles.AdminRoles.Any(IsInRole);

    public bool IsInRole(string role) =>
        Principal?.FindAll(PayaniClaimTypes.Role).Any(claim => string.Equals(claim.Value, role, StringComparison.Ordinal)) == true;

    public Guid RequireUserId() =>
        UserId ?? throw new UnauthorizedAccessException("This operation needs a signed-in user.");

    private Guid? ReadGuid(string claimType) =>
        Guid.TryParse(Principal?.FindFirstValue(claimType), out var value) ? value : null;
}
