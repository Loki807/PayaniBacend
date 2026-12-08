using System.Text.Json;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Common;
using Payani.Identity.Domain.Audit;
using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Admin;

/// <summary>Admin panel: users, admin roles, blocking, and the audit log. Every change is written to the audit log.</summary>
public sealed class AdminUserService(
    IIdentityDbContext db,
    ICurrentUser currentUser,
    IClientContext client,
    TimeProvider time,
    IValidator<SetAdminRolesRequest> rolesValidator,
    IValidator<BlockUserRequest> blockValidator)
{
    private const string ServiceName = "identity";

    public async Task<PagedResult<UserSummary>> ListAsync(UserListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var users = db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            users = users.Where(user => user.PhoneNumber.Contains(term) || (user.FullName != null && user.FullName.Contains(term)) || (user.Email != null && user.Email.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            users = users.Where(user => user.Roles.Any(role => role.Role == query.Role));
        }

        if (query.Status is { } status)
        {
            users = users.Where(user => user.Status == status);
        }

        var total = await users.CountAsync(cancellationToken);
        var items = await users
            .OrderByDescending(user => user.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(user => new
            {
                user.Id,
                user.PhoneNumber,
                user.FullName,
                user.Email,
                Roles = user.Roles.Select(role => role.Role).ToList(),
                user.Status,
                user.BlockedReason,
                user.CreatedAt,
                user.LastLoginAt,
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<UserSummary>(
            items.Select(user => new UserSummary(user.Id, user.PhoneNumber, user.FullName, user.Email, user.Roles.Order(StringComparer.Ordinal).ToArray(), user.Status, user.BlockedReason, user.CreatedAt, user.LastLoginAt)).ToList(),
            page.Page,
            page.PageSize,
            total);
    }

    public async Task<Result<UserSummary>> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().Include(existing => existing.Roles).SingleOrDefaultAsync(existing => existing.Id == userId, cancellationToken);
        return user is null ? IdentityErrors.UserNotFound : ToSummary(user);
    }

    public async Task<Result<UserSummary>> SetAdminRolesAsync(Guid userId, SetAdminRolesRequest request, CancellationToken cancellationToken)
    {
        if (await rolesValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (userId == currentUser.UserId && !request.Roles.Contains(PayaniRoles.SuperAdmin))
        {
            return Error.BusinessRule("user.cannot_demote_self", "You cannot remove your own SuperAdmin role.");
        }

        var user = await db.Users.Include(existing => existing.Roles).SingleOrDefaultAsync(existing => existing.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var before = user.RoleNames;
        var now = time.GetUtcNow().UtcDateTime;
        user.SetAdminRoles(request.Roles.Distinct(StringComparer.Ordinal).ToArray(), now, currentUser.UserId?.ToString());
        Audit("user.set_admin_roles", user.Id, new { before, after = user.RoleNames }, now);
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public async Task<Result<UserSummary>> BlockAsync(Guid userId, BlockUserRequest request, CancellationToken cancellationToken)
    {
        if (await blockValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        if (userId == currentUser.UserId)
        {
            return Error.BusinessRule("user.cannot_block_self", "You cannot block your own account.");
        }

        var user = await db.Users.Include(existing => existing.Roles).SingleOrDefaultAsync(existing => existing.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        var now = time.GetUtcNow().UtcDateTime;
        user.Block(request.Reason);

        // End every session at once; the access token still works until it expires (15 minutes at most).
        var sessions = await db.RefreshTokens.Where(token => token.UserId == userId && token.RevokedAt == null).ToListAsync(cancellationToken);
        sessions.ForEach(token => token.Revoke(now, "user_blocked"));

        Audit("user.block", user.Id, new { request.Reason }, now);
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public async Task<Result<UserSummary>> UnblockAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.Include(existing => existing.Roles).SingleOrDefaultAsync(existing => existing.Id == userId, cancellationToken);
        if (user is null)
        {
            return IdentityErrors.UserNotFound;
        }

        user.Unblock();
        Audit("user.unblock", user.Id, null, time.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(cancellationToken);
        return ToSummary(user);
    }

    public async Task<PagedResult<AuditLogItem>> AuditLogAsync(AuditLogQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var entries = db.AuditLog.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.EntityType))
        {
            entries = entries.Where(entry => entry.EntityType == query.EntityType);
        }

        if (!string.IsNullOrWhiteSpace(query.EntityId))
        {
            entries = entries.Where(entry => entry.EntityId == query.EntityId);
        }

        if (query.ActorUserId is { } actor)
        {
            entries = entries.Where(entry => entry.ActorUserId == actor);
        }

        if (query.FromUtc is { } from)
        {
            entries = entries.Where(entry => entry.OccurredAt >= from);
        }

        if (query.ToUtc is { } to)
        {
            entries = entries.Where(entry => entry.OccurredAt < to);
        }

        var total = await entries.CountAsync(cancellationToken);
        var items = await entries.OrderByDescending(entry => entry.OccurredAt)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(entry => new AuditLogItem(entry.Id, entry.ActorUserId, entry.ActorPhone, entry.Service, entry.Action, entry.EntityType, entry.EntityId, entry.Details, entry.IpAddress, entry.OccurredAt))
            .ToListAsync(cancellationToken);
        return new PagedResult<AuditLogItem>(items, page.Page, page.PageSize, total);
    }

    private void Audit(string action, Guid userId, object? details, DateTime now) =>
        db.AuditLog.Add(new AuditLogEntry(
            currentUser.UserId,
            currentUser.PhoneNumber,
            ServiceName,
            action,
            nameof(User),
            userId.ToString(),
            details is null ? null : JsonSerializer.Serialize(details),
            client.IpAddress,
            now));

    private static UserSummary ToSummary(User user) =>
        new(user.Id, user.PhoneNumber, user.FullName, user.Email, user.RoleNames, user.Status, user.BlockedReason, user.CreatedAt, user.LastLoginAt);
}

public sealed class SetAdminRolesRequestValidator : AbstractValidator<SetAdminRolesRequest>
{
    public SetAdminRolesRequestValidator() =>
        RuleForEach(request => request.Roles)
            .Must(role => PayaniRoles.AdminRoles.Contains(role))
            .WithMessage("Each role must be SuperAdmin, Operations, Finance or Support.");
}

public sealed class BlockUserRequestValidator : AbstractValidator<BlockUserRequest>
{
    public BlockUserRequestValidator() => RuleFor(request => request.Reason).NotEmpty().MaximumLength(300);
}
