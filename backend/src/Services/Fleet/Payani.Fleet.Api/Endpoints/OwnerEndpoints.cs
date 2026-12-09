using Microsoft.AspNetCore.Mvc;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Application.Documents;
using Payani.Fleet.Application.Drivers;
using Payani.Fleet.Application.Owners;
using Payani.Fleet.Application.Vehicles;
using Payani.Fleet.Domain;
using Payani.ServiceDefaults.Http;

namespace Payani.Fleet.Api.Endpoints;

/// <summary>
/// Endpoints for owners managing their own account. Any signed-in user can apply to become an owner, so these use the
/// "authenticated" policy and every query is limited to the owner account linked to the caller's user id.
/// </summary>
public static class OwnerEndpoints
{
    public static IEndpointRouteBuilder MapOwnerEndpoints(this IEndpointRouteBuilder app)
    {
        var fleet = app.MapGroup("/api/fleet").RequireAuthorization(PayaniPolicies.Authenticated);

        var owners = fleet.MapGroup("/owners").WithTags("Owner account");
        owners.MapPost("/", async (RegisterOwnerRequest request, OwnerService service, CancellationToken cancellationToken) =>
                (await service.RegisterAsync(request, cancellationToken)).ToCreatedResult(_ => "/api/fleet/owners/me"))
            .WithSummary("Apply to become an owner (an admin reviews the application)")
            .Produces<OwnerResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        owners.MapGet("/me", async (OwnerService service, CancellationToken cancellationToken) =>
                (await service.GetMineAsync(cancellationToken)).ToHttpResult())
            .WithSummary("My owner account, its review status and the documents still needed")
            .Produces<OwnerResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        owners.MapPut("/me", async (UpdateOwnerRequest request, OwnerService service, CancellationToken cancellationToken) =>
                (await service.UpdateMineAsync(request, cancellationToken)).ToHttpResult())
            .Produces<OwnerResponse>()
            .ProducesValidationProblem();
        owners.MapPut("/me/bank-account", async (BankAccountRequest request, OwnerService service, CancellationToken cancellationToken) =>
                (await service.SetBankAccountAsync(request, cancellationToken)).ToHttpResult())
            .WithSummary("Set the bank account for payouts")
            .Produces<OwnerResponse>()
            .ProducesValidationProblem();

        var vehicles = fleet.MapGroup("/vehicles").WithTags("My vehicles");
        vehicles.MapGet("/", async (VehicleService service, CancellationToken cancellationToken) =>
                (await service.ListMineAsync(cancellationToken)).ToHttpResult())
            .Produces<IReadOnlyList<VehicleResponse>>();
        vehicles.MapGet("/{vehicleId:guid}", async (Guid vehicleId, VehicleService service, CancellationToken cancellationToken) =>
                (await service.GetMineAsync(vehicleId, cancellationToken)).ToHttpResult())
            .Produces<VehicleResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        vehicles.MapPost("/", async (RegisterVehicleRequest request, VehicleService service, CancellationToken cancellationToken) =>
                (await service.RegisterAsync(request, cancellationToken)).ToCreatedResult(vehicle => $"/api/fleet/vehicles/{vehicle.Id}"))
            .Produces<VehicleResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);
        vehicles.MapPut("/{vehicleId:guid}", async (Guid vehicleId, UpdateVehicleRequest request, VehicleService service, CancellationToken cancellationToken) =>
                (await service.UpdateAsync(vehicleId, request, cancellationToken)).ToHttpResult())
            .Produces<VehicleResponse>()
            .ProducesValidationProblem();

        var drivers = fleet.MapGroup("/drivers").WithTags("My drivers");
        drivers.MapGet("/", async (DriverService service, CancellationToken cancellationToken) =>
                (await service.ListMineAsync(cancellationToken)).ToHttpResult())
            .Produces<IReadOnlyList<DriverResponse>>();
        drivers.MapGet("/{driverId:guid}", async (Guid driverId, DriverService service, CancellationToken cancellationToken) =>
                (await service.GetMineAsync(driverId, cancellationToken)).ToHttpResult())
            .Produces<DriverResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        drivers.MapPost("/", async (RegisterDriverRequest request, DriverService service, CancellationToken cancellationToken) =>
                (await service.RegisterAsync(request, cancellationToken)).ToCreatedResult(driver => $"/api/fleet/drivers/{driver.Id}"))
            .Produces<DriverResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();
        drivers.MapPut("/{driverId:guid}/licence", async (Guid driverId, RenewLicenceRequest request, DriverService service, CancellationToken cancellationToken) =>
                (await service.RenewLicenceAsync(driverId, request, cancellationToken)).ToHttpResult())
            .Produces<DriverResponse>();
        drivers.MapPost("/{driverId:guid}/activate", async (Guid driverId, DriverService service, CancellationToken cancellationToken) =>
                (await service.SetActiveAsync(driverId, true, cancellationToken)).ToHttpResult())
            .Produces<DriverResponse>();
        drivers.MapPost("/{driverId:guid}/deactivate", async (Guid driverId, DriverService service, CancellationToken cancellationToken) =>
                (await service.SetActiveAsync(driverId, false, cancellationToken)).ToHttpResult())
            .Produces<DriverResponse>();

        var documents = fleet.MapGroup("/documents").WithTags("My documents");
        documents.MapPost("/", UploadAsync)
            .WithSummary("Upload a document or photo (PDF, JPEG, PNG or WebP, up to 10 MB)")
            .DisableAntiforgery()
            .Accepts<IFormFile>("multipart/form-data")
            .Produces<DocumentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
        documents.MapGet("/", async (DocumentSubject? subject, Guid? subjectId, DocumentService service, CancellationToken cancellationToken) =>
                (await service.ListMineAsync(subject, subjectId, cancellationToken)).ToHttpResult())
            .Produces<IReadOnlyList<DocumentResponse>>();
        documents.MapGet("/{documentId:guid}/file", async (Guid documentId, DocumentService service, CancellationToken cancellationToken) =>
                (await service.OpenMineAsync(documentId, cancellationToken)).ToFileResult())
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> UploadAsync(
        [FromForm] DocumentSubject subject,
        [FromForm] Guid subjectId,
        [FromForm] DocumentType documentType,
        [FromForm] string? documentNumber,
        [FromForm] DateOnly? expiresOn,
        IFormFile file,
        DocumentService service,
        CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var result = await service.UploadAsync(
            new UploadDocumentCommand(subject, subjectId, documentType, documentNumber, expiresOn, file.FileName, file.Length, content),
            cancellationToken);
        return result.ToCreatedResult(document => $"/api/fleet/documents/{document.Id}/file");
    }
}

internal static class DocumentFileResults
{
    public static IResult ToFileResult(this BuildingBlocks.Application.Results.Result<DocumentFile> result) =>
        result.IsSuccess
            ? Results.Stream(result.Value.Content, result.Value.ContentType, result.Value.FileName)
            : result.Error.ToProblem();
}
