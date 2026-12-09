using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Fleet.Application.Admin;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Application.Documents;
using Payani.Fleet.Domain;
using Payani.ServiceDefaults.Http;

namespace Payani.Fleet.Api.Endpoints;

/// <summary>Admin panel: review queues and approvals. Support can look; Operations and SuperAdmin decide.</summary>
public static class FleetAdminEndpoints
{
    public static IEndpointRouteBuilder MapFleetAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/fleet/admin").WithTags("Admin: fleet");

        admin.MapGet("/summary", async (FleetAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.SummaryAsync(cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .WithSummary("Counts for the dashboard: what is waiting for review")
            .Produces<FleetSummary>();

        // Owners
        admin.MapGet("/owners", async (ReviewStatus? status, string? search, int? page, int? pageSize, FleetAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListOwnersAsync(new FleetListQuery(status, search, null, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<AdminOwnerListItem>>();
        admin.MapGet("/owners/{ownerId:guid}", async (Guid ownerId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.GetOwnerAsync(ownerId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<AdminOwnerDetail>();
        admin.MapPost("/owners/{ownerId:guid}/approve", async (Guid ownerId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.ApproveOwnerAsync(ownerId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Approve an owner (needs accepted NIC, and business registration for companies)")
            .Produces<AdminOwnerDetail>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/owners/{ownerId:guid}/reject", async (Guid ownerId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.RejectOwnerAsync(ownerId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminOwnerDetail>();
        admin.MapPost("/owners/{ownerId:guid}/suspend", async (Guid ownerId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.SuspendOwnerAsync(ownerId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminOwnerDetail>();

        // Vehicles
        admin.MapGet("/vehicles", async (ReviewStatus? status, string? search, Guid? ownerId, int? page, int? pageSize, FleetAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListVehiclesAsync(new FleetListQuery(status, search, ownerId, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<AdminVehicleListItem>>();
        admin.MapGet("/vehicles/{vehicleId:guid}", async (Guid vehicleId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.GetVehicleAsync(vehicleId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<AdminVehicleDetail>();
        admin.MapPost("/vehicles/{vehicleId:guid}/approve", async (Guid vehicleId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.ApproveVehicleAsync(vehicleId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .WithSummary("Approve a vehicle (owner approved; registration, insurance, revenue licence, and route permit for buses)")
            .Produces<AdminVehicleDetail>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/vehicles/{vehicleId:guid}/reject", async (Guid vehicleId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.RejectVehicleAsync(vehicleId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminVehicleDetail>();
        admin.MapPost("/vehicles/{vehicleId:guid}/suspend", async (Guid vehicleId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.SuspendVehicleAsync(vehicleId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminVehicleDetail>();

        // Drivers
        admin.MapGet("/drivers", async (ReviewStatus? status, string? search, Guid? ownerId, int? page, int? pageSize, FleetAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListDriversAsync(new FleetListQuery(status, search, ownerId, page ?? 1, pageSize ?? PageRequest.DefaultPageSize), cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<AdminDriverListItem>>();
        admin.MapGet("/drivers/{driverId:guid}", async (Guid driverId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.GetDriverAsync(driverId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<AdminDriverDetail>();
        admin.MapPost("/drivers/{driverId:guid}/approve", async (Guid driverId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.ApproveDriverAsync(driverId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminDriverDetail>()
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        admin.MapPost("/drivers/{driverId:guid}/reject", async (Guid driverId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.RejectDriverAsync(driverId, request, suspend: false, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminDriverDetail>();
        admin.MapPost("/drivers/{driverId:guid}/suspend", async (Guid driverId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.RejectDriverAsync(driverId, request, suspend: true, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<AdminDriverDetail>();

        // Documents
        admin.MapGet("/documents/pending", async (int? page, int? pageSize, FleetAdminService service, CancellationToken cancellationToken) =>
                Results.Ok(await service.ListPendingDocumentsAsync(page ?? 1, pageSize ?? PageRequest.DefaultPageSize, cancellationToken)))
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces<PagedResult<DocumentResponse>>();
        admin.MapGet("/documents/{documentId:guid}/file", async (Guid documentId, DocumentService service, CancellationToken cancellationToken) =>
                (await service.OpenAnyAsync(documentId, cancellationToken)).ToFileResult())
            .RequireAuthorization(PayaniPolicies.Support)
            .Produces(StatusCodes.Status200OK);
        admin.MapPost("/documents/{documentId:guid}/accept", async (Guid documentId, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.AcceptDocumentAsync(documentId, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<DocumentResponse>();
        admin.MapPost("/documents/{documentId:guid}/reject", async (Guid documentId, ReasonRequest request, FleetAdminService service, CancellationToken cancellationToken) =>
                (await service.RejectDocumentAsync(documentId, request, cancellationToken)).ToHttpResult())
            .RequireAuthorization(PayaniPolicies.Operations)
            .Produces<DocumentResponse>();

        return app;
    }
}
