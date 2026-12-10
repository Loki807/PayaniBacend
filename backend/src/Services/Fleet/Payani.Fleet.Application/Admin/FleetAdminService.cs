using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.BuildingBlocks.Domain;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Admin;

public sealed record FleetListQuery(ReviewStatus? Status, string? Search, Guid? OwnerId, int Page = 1, int PageSize = 20);

public sealed record ReasonRequest(string Reason);

public sealed record AdminOwnerListItem(Guid Id, string BusinessName, string ContactName, string PhoneNumber, string City, OwnerType OwnerType, ReviewStatus Status, DateTime CreatedAt, int Vehicles, int Drivers, int PendingDocuments);

public sealed record AdminVehicleListItem(Guid Id, Guid OwnerId, string OwnerName, string RegistrationNumber, BuildingBlocks.Contracts.Common.VehicleType VehicleType, string Make, string Model, int SeatCount, bool HasAirConditioning, ReviewStatus Status, DateTime CreatedAt, int PendingDocuments);

public sealed record AdminDriverListItem(Guid Id, Guid OwnerId, string OwnerName, string FullName, string PhoneNumber, DateOnly LicenceExpiresOn, bool IsActive, ReviewStatus Status, DateTime CreatedAt, int PendingDocuments);

public sealed record AdminOwnerDetail(OwnerResponse Owner, IReadOnlyList<VehicleResponse> Vehicles, IReadOnlyList<DriverResponse> Drivers, IReadOnlyList<DocumentResponse> Documents);

public sealed record AdminVehicleDetail(VehicleResponse Vehicle, string OwnerName, ReviewStatus OwnerStatus, IReadOnlyList<DocumentResponse> Documents);

public sealed record AdminDriverDetail(DriverResponse Driver, string OwnerName, ReviewStatus OwnerStatus, IReadOnlyList<DocumentResponse> Documents);

public sealed record FleetSummary(int PendingOwners, int PendingVehicles, int PendingDrivers, int PendingDocuments, int DocumentsExpiringIn30Days, int ApprovedOwners, int ApprovedVehicles);

/// <summary>
/// Admin review of owners, vehicles, drivers and their documents. Approving checks that the required documents
/// are accepted and in date, then publishes the matching integration event through the outbox.
/// </summary>
public sealed class FleetAdminService(
    IFleetDbContext db,
    ICurrentUser currentUser,
    IIntegrationEventPublisher events,
    TimeProvider time,
    IValidator<ReasonRequest> reasonValidator)
{
    public async Task<FleetSummary> SummaryAsync(CancellationToken cancellationToken)
    {
        var soon = Today().AddDays(30);
        return new FleetSummary(
            await db.Owners.CountAsync(owner => owner.Status == ReviewStatus.PendingReview, cancellationToken),
            await db.Vehicles.CountAsync(vehicle => vehicle.Status == ReviewStatus.PendingReview, cancellationToken),
            await db.Drivers.CountAsync(driver => driver.Status == ReviewStatus.PendingReview, cancellationToken),
            await db.Documents.CountAsync(document => document.Status == DocumentStatus.Pending, cancellationToken),
            await db.Documents.CountAsync(document => document.Status == DocumentStatus.Accepted && document.ExpiresOn != null && document.ExpiresOn <= soon, cancellationToken),
            await db.Owners.CountAsync(owner => owner.Status == ReviewStatus.Approved, cancellationToken),
            await db.Vehicles.CountAsync(vehicle => vehicle.Status == ReviewStatus.Approved, cancellationToken));
    }

    // ---------------- Owners ----------------

    public async Task<PagedResult<AdminOwnerListItem>> ListOwnersAsync(FleetListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var owners = db.Owners.AsNoTracking();
        if (query.Status is { } status)
        {
            owners = owners.Where(owner => owner.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            owners = owners.Where(owner => owner.BusinessName.Contains(term) || owner.ContactName.Contains(term) || owner.PhoneNumber.Contains(term) || owner.NicNumber.Contains(term));
        }

        var total = await owners.CountAsync(cancellationToken);
        var items = await owners.OrderBy(owner => owner.Status).ThenByDescending(owner => owner.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(owner => new AdminOwnerListItem(
                owner.Id, owner.BusinessName, owner.ContactName, owner.PhoneNumber, owner.City, owner.OwnerType, owner.Status, owner.CreatedAt,
                db.Vehicles.Count(vehicle => vehicle.OwnerId == owner.Id),
                db.Drivers.Count(driver => driver.OwnerId == owner.Id),
                db.Documents.Count(document => document.OwnerId == owner.Id && document.Status == DocumentStatus.Pending)))
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminOwnerListItem>(items, page.Page, page.PageSize, total);
    }

    public async Task<Result<AdminOwnerDetail>> GetOwnerAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var owner = await db.Owners.AsNoTracking().SingleOrDefaultAsync(existing => existing.Id == ownerId, cancellationToken);
        if (owner is null)
        {
            return FleetErrors.OwnerNotFound;
        }

        var today = Today();
        var documents = await db.Documents.AsNoTracking().Where(document => document.OwnerId == ownerId)
            .OrderByDescending(document => document.CreatedAt).ToListAsync(cancellationToken);
        var bySubject = documents.ToLookup(document => document.SubjectId);
        var vehicles = await db.Vehicles.AsNoTracking().Where(vehicle => vehicle.OwnerId == ownerId).OrderBy(vehicle => vehicle.RegistrationNumber).ToListAsync(cancellationToken);
        var drivers = await db.Drivers.AsNoTracking().Where(driver => driver.OwnerId == ownerId).OrderBy(driver => driver.FullName).ToListAsync(cancellationToken);

        return new AdminOwnerDetail(
            owner.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForOwner(owner.OwnerType), bySubject[owner.Id], today)),
            vehicles.Select(vehicle => vehicle.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForVehicle(vehicle.VehicleType), bySubject[vehicle.Id], today))).ToList(),
            drivers.Select(driver => driver.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForDriver(), bySubject[driver.Id], today))).ToList(),
            documents.Select(document => document.ToResponse(today)).ToList());
    }

    public async Task<Result<AdminOwnerDetail>> ApproveOwnerAsync(Guid ownerId, CancellationToken cancellationToken)
    {
        var owner = await db.Owners.SingleOrDefaultAsync(existing => existing.Id == ownerId, cancellationToken);
        if (owner is null)
        {
            return FleetErrors.OwnerNotFound;
        }

        var missing = DocumentRules.Missing(DocumentRules.RequiredForOwner(owner.OwnerType), await DocumentsOfAsync(ownerId, cancellationToken), Today());
        if (missing.Count > 0)
        {
            return FleetErrors.DocumentsMissing(missing);
        }

        var adminId = currentUser.RequireUserId();
        var wasApproved = owner.IsApproved;
        owner.Approve(adminId, Now());
        if (!wasApproved)
        {
            await events.PublishAsync(new OwnerApproved(owner.Id, owner.UserId, owner.BusinessName, owner.PhoneNumber, adminId), cancellationToken);
            await events.PublishAsync(owner.ToPayeeUpdated(), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetOwnerAsync(ownerId, cancellationToken);
    }

    public Task<Result<AdminOwnerDetail>> RejectOwnerAsync(Guid ownerId, ReasonRequest request, CancellationToken cancellationToken) =>
        ReviewOwnerAsync(ownerId, request, suspend: false, cancellationToken);

    public Task<Result<AdminOwnerDetail>> SuspendOwnerAsync(Guid ownerId, ReasonRequest request, CancellationToken cancellationToken) =>
        ReviewOwnerAsync(ownerId, request, suspend: true, cancellationToken);

    private async Task<Result<AdminOwnerDetail>> ReviewOwnerAsync(Guid ownerId, ReasonRequest request, bool suspend, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var owner = await db.Owners.SingleOrDefaultAsync(existing => existing.Id == ownerId, cancellationToken);
        if (owner is null)
        {
            return FleetErrors.OwnerNotFound;
        }

        var adminId = currentUser.RequireUserId();
        if (suspend)
        {
            owner.Suspend(adminId, request.Reason, Now());
            await events.PublishAsync(new OwnerSuspended(owner.Id, owner.UserId, request.Reason.Trim(), adminId), cancellationToken);
        }
        else
        {
            owner.Reject(adminId, request.Reason, Now());
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetOwnerAsync(ownerId, cancellationToken);
    }

    // ---------------- Vehicles ----------------

    public async Task<PagedResult<AdminVehicleListItem>> ListVehiclesAsync(FleetListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var vehicles = db.Vehicles.AsNoTracking();
        if (query.Status is { } status)
        {
            vehicles = vehicles.Where(vehicle => vehicle.Status == status);
        }

        if (query.OwnerId is { } ownerId)
        {
            vehicles = vehicles.Where(vehicle => vehicle.OwnerId == ownerId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToUpperInvariant();
            vehicles = vehicles.Where(vehicle => vehicle.RegistrationNumber.Contains(term) || vehicle.Make.Contains(term) || vehicle.Model.Contains(term));
        }

        var total = await vehicles.CountAsync(cancellationToken);
        var items = await vehicles.OrderBy(vehicle => vehicle.Status).ThenByDescending(vehicle => vehicle.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(vehicle => new AdminVehicleListItem(
                vehicle.Id, vehicle.OwnerId,
                db.Owners.Where(owner => owner.Id == vehicle.OwnerId).Select(owner => owner.BusinessName).FirstOrDefault() ?? string.Empty,
                vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.Make, vehicle.Model, vehicle.SeatCount, vehicle.HasAirConditioning,
                vehicle.Status, vehicle.CreatedAt,
                db.Documents.Count(document => document.SubjectId == vehicle.Id && document.Status == DocumentStatus.Pending)))
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminVehicleListItem>(items, page.Page, page.PageSize, total);
    }

    public async Task<Result<AdminVehicleDetail>> GetVehicleAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.AsNoTracking().SingleOrDefaultAsync(existing => existing.Id == vehicleId, cancellationToken);
        if (vehicle is null)
        {
            return FleetErrors.VehicleNotFound;
        }

        var owner = await db.Owners.AsNoTracking().SingleAsync(existing => existing.Id == vehicle.OwnerId, cancellationToken);
        var documents = await DocumentsOfAsync(vehicleId, cancellationToken);
        var today = Today();
        return new AdminVehicleDetail(
            vehicle.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForVehicle(vehicle.VehicleType), documents, today)),
            owner.BusinessName, owner.Status,
            documents.OrderByDescending(document => document.CreatedAt).Select(document => document.ToResponse(today)).ToList());
    }

    public async Task<Result<AdminVehicleDetail>> ApproveVehicleAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicle = await db.Vehicles.SingleOrDefaultAsync(existing => existing.Id == vehicleId, cancellationToken);
        if (vehicle is null)
        {
            return FleetErrors.VehicleNotFound;
        }

        if (!await db.Owners.AnyAsync(owner => owner.Id == vehicle.OwnerId && owner.Status == ReviewStatus.Approved, cancellationToken))
        {
            return FleetErrors.OwnerNotApproved;
        }

        var missing = DocumentRules.Missing(DocumentRules.RequiredForVehicle(vehicle.VehicleType), await DocumentsOfAsync(vehicleId, cancellationToken), Today());
        if (missing.Count > 0)
        {
            return FleetErrors.DocumentsMissing(missing);
        }

        var adminId = currentUser.RequireUserId();
        var wasApproved = vehicle.IsApproved;
        vehicle.Approve(adminId, Now());
        if (!wasApproved)
        {
            await events.PublishAsync(new VehicleApproved(vehicle.Id, vehicle.OwnerId, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.SeatCount, vehicle.HasAirConditioning, adminId), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetVehicleAsync(vehicleId, cancellationToken);
    }

    public Task<Result<AdminVehicleDetail>> RejectVehicleAsync(Guid vehicleId, ReasonRequest request, CancellationToken cancellationToken) =>
        ReviewVehicleAsync(vehicleId, request, suspend: false, cancellationToken);

    public Task<Result<AdminVehicleDetail>> SuspendVehicleAsync(Guid vehicleId, ReasonRequest request, CancellationToken cancellationToken) =>
        ReviewVehicleAsync(vehicleId, request, suspend: true, cancellationToken);

    private async Task<Result<AdminVehicleDetail>> ReviewVehicleAsync(Guid vehicleId, ReasonRequest request, bool suspend, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var vehicle = await db.Vehicles.SingleOrDefaultAsync(existing => existing.Id == vehicleId, cancellationToken);
        if (vehicle is null)
        {
            return FleetErrors.VehicleNotFound;
        }

        var adminId = currentUser.RequireUserId();
        if (suspend)
        {
            vehicle.Suspend(adminId, request.Reason, Now());
            await events.PublishAsync(new VehicleSuspended(vehicle.Id, vehicle.OwnerId, request.Reason.Trim(), adminId), cancellationToken);
        }
        else
        {
            vehicle.Reject(adminId, request.Reason, Now());
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetVehicleAsync(vehicleId, cancellationToken);
    }

    // ---------------- Drivers ----------------

    public async Task<PagedResult<AdminDriverListItem>> ListDriversAsync(FleetListQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var page = new PageRequest(query.Page, query.PageSize);
        var drivers = db.Drivers.AsNoTracking();
        if (query.Status is { } status)
        {
            drivers = drivers.Where(driver => driver.Status == status);
        }

        if (query.OwnerId is { } ownerId)
        {
            drivers = drivers.Where(driver => driver.OwnerId == ownerId);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            drivers = drivers.Where(driver => driver.FullName.Contains(term) || driver.PhoneNumber.Contains(term) || driver.NicNumber.Contains(term));
        }

        var total = await drivers.CountAsync(cancellationToken);
        var items = await drivers.OrderBy(driver => driver.Status).ThenByDescending(driver => driver.CreatedAt)
            .Skip(page.Skip).Take(page.PageSize)
            .Select(driver => new AdminDriverListItem(
                driver.Id, driver.OwnerId,
                db.Owners.Where(owner => owner.Id == driver.OwnerId).Select(owner => owner.BusinessName).FirstOrDefault() ?? string.Empty,
                driver.FullName, driver.PhoneNumber, driver.LicenceExpiresOn, driver.IsActive, driver.Status, driver.CreatedAt,
                db.Documents.Count(document => document.SubjectId == driver.Id && document.Status == DocumentStatus.Pending)))
            .ToListAsync(cancellationToken);
        return new PagedResult<AdminDriverListItem>(items, page.Page, page.PageSize, total);
    }

    public async Task<Result<AdminDriverDetail>> GetDriverAsync(Guid driverId, CancellationToken cancellationToken)
    {
        var driver = await db.Drivers.AsNoTracking().SingleOrDefaultAsync(existing => existing.Id == driverId, cancellationToken);
        if (driver is null)
        {
            return FleetErrors.DriverNotFound;
        }

        var owner = await db.Owners.AsNoTracking().SingleAsync(existing => existing.Id == driver.OwnerId, cancellationToken);
        var documents = await DocumentsOfAsync(driverId, cancellationToken);
        var today = Today();
        return new AdminDriverDetail(
            driver.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForDriver(), documents, today)),
            owner.BusinessName, owner.Status,
            documents.OrderByDescending(document => document.CreatedAt).Select(document => document.ToResponse(today)).ToList());
    }

    public async Task<Result<AdminDriverDetail>> ApproveDriverAsync(Guid driverId, CancellationToken cancellationToken)
    {
        var driver = await db.Drivers.SingleOrDefaultAsync(existing => existing.Id == driverId, cancellationToken);
        if (driver is null)
        {
            return FleetErrors.DriverNotFound;
        }

        if (!await db.Owners.AnyAsync(owner => owner.Id == driver.OwnerId && owner.Status == ReviewStatus.Approved, cancellationToken))
        {
            return FleetErrors.OwnerNotApproved;
        }

        if (driver.LicenceExpiresOn < Today())
        {
            return Error.BusinessRule("driver.licence_expired", "The driving licence has expired.");
        }

        var missing = DocumentRules.Missing(DocumentRules.RequiredForDriver(), await DocumentsOfAsync(driverId, cancellationToken), Today());
        if (missing.Count > 0)
        {
            return FleetErrors.DocumentsMissing(missing);
        }

        var adminId = currentUser.RequireUserId();
        var wasApproved = driver.IsApproved;
        driver.Approve(adminId, Now());
        if (!wasApproved)
        {
            await events.PublishAsync(new DriverApproved(driver.Id, driver.OwnerId, driver.FullName, driver.PhoneNumber, adminId), cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetDriverAsync(driverId, cancellationToken);
    }

    public async Task<Result<AdminDriverDetail>> RejectDriverAsync(Guid driverId, ReasonRequest request, bool suspend, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var driver = await db.Drivers.SingleOrDefaultAsync(existing => existing.Id == driverId, cancellationToken);
        if (driver is null)
        {
            return FleetErrors.DriverNotFound;
        }

        if (suspend)
        {
            driver.Suspend(currentUser.RequireUserId(), request.Reason, Now());
        }
        else
        {
            driver.Reject(currentUser.RequireUserId(), request.Reason, Now());
        }

        await db.SaveChangesAsync(cancellationToken);
        return await GetDriverAsync(driverId, cancellationToken);
    }

    // ---------------- Documents ----------------

    public async Task<PagedResult<DocumentResponse>> ListPendingDocumentsAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var request = new PageRequest(page, pageSize);
        var pending = db.Documents.AsNoTracking().Where(document => document.Status == DocumentStatus.Pending);
        var total = await pending.CountAsync(cancellationToken);
        var today = Today();
        var items = await pending.OrderBy(document => document.CreatedAt).Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<DocumentResponse>(items.Select(document => document.ToResponse(today)).ToList(), request.Page, request.PageSize, total);
    }

    public async Task<Result<DocumentResponse>> AcceptDocumentAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await db.Documents.SingleOrDefaultAsync(existing => existing.Id == documentId, cancellationToken);
        if (document is null)
        {
            return FleetErrors.DocumentNotFound;
        }

        if (document.IsExpired(Today()))
        {
            return Error.BusinessRule("document.expired", "This document has expired. Ask the owner to upload a current one.");
        }

        document.Accept(currentUser.RequireUserId(), Now());
        await db.SaveChangesAsync(cancellationToken);
        return document.ToResponse(Today());
    }

    public async Task<Result<DocumentResponse>> RejectDocumentAsync(Guid documentId, ReasonRequest request, CancellationToken cancellationToken)
    {
        if (await reasonValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var document = await db.Documents.SingleOrDefaultAsync(existing => existing.Id == documentId, cancellationToken);
        if (document is null)
        {
            return FleetErrors.DocumentNotFound;
        }

        document.Reject(currentUser.RequireUserId(), request.Reason, Now());
        await db.SaveChangesAsync(cancellationToken);
        return document.ToResponse(Today());
    }

    private async Task<List<FleetDocument>> DocumentsOfAsync(Guid subjectId, CancellationToken cancellationToken) =>
        await db.Documents.AsNoTracking().Where(document => document.SubjectId == subjectId).ToListAsync(cancellationToken);

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private DateOnly Today() => DateOnly.FromDateTime(SriLankaTime.ToLocal(Now()));
}

internal sealed class ReasonValidator : AbstractValidator<ReasonRequest>
{
    public ReasonValidator() => RuleFor(request => request.Reason).NotEmpty().MaximumLength(500);
}
