using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Admin;

public sealed record UserListQuery(string? Search, string? Role, UserStatus? Status, int Page = 1, int PageSize = 20);

public sealed record UserSummary(
    Guid Id,
    string PhoneNumber,
    string? FullName,
    string? Email,
    IReadOnlyList<string> Roles,
    UserStatus Status,
    string? BlockedReason,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

public sealed record SetAdminRolesRequest(IReadOnlyList<string> Roles);

public sealed record BlockUserRequest(string Reason);

public sealed record AuditLogQuery(string? EntityType, string? EntityId, Guid? ActorUserId, DateTime? FromUtc, DateTime? ToUtc, int Page = 1, int PageSize = 50);

public sealed record AuditLogItem(
    Guid Id,
    Guid? ActorUserId,
    string? ActorPhone,
    string Service,
    string Action,
    string EntityType,
    string EntityId,
    string? Details,
    string? IpAddress,
    DateTime OccurredAt);
