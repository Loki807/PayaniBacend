using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Identity.Application.Admin;
using Payani.Identity.Domain.Users;
using Payani.ServiceDefaults.Http;

namespace Payani.Identity.Api.Endpoints;

public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/identity/admin").WithTags("Admin: users");

        admin.MapGet("/users", async (string? search, string? role, UserStatus? status, int? page, int? pageSize, AdminUserService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListAsync(new UserListQuery(search, role, status, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .WithSummary("Search users by phone, name or email")
            .Produces<PagedResult<UserSummary>>();

        admin.MapGet("/users/{userId:guid}", async (Guid userId, AdminUserService service, CancellationToken cancellationToken) =>
                (await service.GetAsync(userId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<UserSummary>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        admin.MapPut("/users/{userId:guid}/admin-roles", async (Guid userId, SetAdminRolesRequest request, AdminUserService service, CancellationToken cancellationToken) =>
                (await service.SetAdminRolesAsync(userId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.SuperAdmin)
            .WithSummary("Set a user's admin roles (SuperAdmin only)")
            .Produces<UserSummary>()
            .ProducesValidationProblem();

        admin.MapPost("/users/{userId:guid}/block", async (Guid userId, BlockUserRequest request, AdminUserService service, CancellationToken cancellationToken) =>
                (await service.BlockAsync(userId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Block a user and end all their sessions")
            .Produces<UserSummary>();

        admin.MapPost("/users/{userId:guid}/unblock", async (Guid userId, AdminUserService service, CancellationToken cancellationToken) =>
                (await service.UnblockAsync(userId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<UserSummary>();

        admin.MapGet("/audit-log", async (string? entityType, string? entityId, Guid? actorUserId, DateTime? fromUtc, DateTime? toUtc, int? page, int? pageSize, AdminUserService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.AuditLogAsync(new AuditLogQuery(entityType, entityId, actorUserId, fromUtc, toUtc, page ?? 1, pageSize ?? 50), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.SuperAdmin)
            .WithTags("Admin: audit log")
            .Produces<PagedResult<AuditLogItem>>();

        return app;
    }
}
