using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Domain;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Drivers;

public sealed record RegisterDriverRequest(string FullName, string PhoneNumber, string NicNumber, string LicenceNumber, DateOnly LicenceExpiresOn);

public sealed record RenewLicenceRequest(string LicenceNumber, DateOnly LicenceExpiresOn);

/// <summary>An owner's own drivers.</summary>
public sealed class DriverService(
    IFleetDbContext db,
    OwnerContext ownerContext,
    TimeProvider time,
    IValidator<RegisterDriverRequest> registerValidator,
    IValidator<RenewLicenceRequest> renewValidator)
{
    public async Task<Result<IReadOnlyList<DriverResponse>>> ListMineAsync(CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: true, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var drivers = await db.Drivers.AsNoTracking().Where(driver => driver.OwnerId == owner.Value.Id)
            .OrderBy(driver => driver.FullName).ToListAsync(cancellationToken);
        var documents = await LoadDocumentsAsync(drivers.Select(driver => driver.Id).ToList(), cancellationToken);
        return drivers.Select(driver => ToResponse(driver, documents)).ToList();
    }

    public async Task<Result<DriverResponse>> GetMineAsync(Guid driverId, CancellationToken cancellationToken)
    {
        var driver = await FindMineAsync(driverId, allowSuspended: true, cancellationToken);
        return driver.IsFailure ? driver.Error : await ToResponseAsync(driver.Value, cancellationToken);
    }

    public async Task<Result<DriverResponse>> RegisterAsync(RegisterDriverRequest request, CancellationToken cancellationToken)
    {
        if (await registerValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: false, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var phone = PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber);
        if (await db.Drivers.AnyAsync(driver => driver.OwnerId == owner.Value.Id && driver.PhoneNumber == phone, cancellationToken))
        {
            return FleetErrors.DriverPhoneTaken;
        }

        var driver = Driver.Register(owner.Value.Id, request.FullName, phone, request.NicNumber, request.LicenceNumber, request.LicenceExpiresOn, Today());
        db.Drivers.Add(driver);
        await db.SaveChangesAsync(cancellationToken);
        return driver.ToResponse(DocumentRules.RequiredForDriver());
    }

    public async Task<Result<DriverResponse>> RenewLicenceAsync(Guid driverId, RenewLicenceRequest request, CancellationToken cancellationToken)
    {
        if (await renewValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var driver = await FindMineAsync(driverId, allowSuspended: false, cancellationToken);
        if (driver.IsFailure)
        {
            return driver.Error;
        }

        driver.Value.RenewLicence(request.LicenceNumber, request.LicenceExpiresOn);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(driver.Value, cancellationToken);
    }

    public async Task<Result<DriverResponse>> SetActiveAsync(Guid driverId, bool active, CancellationToken cancellationToken)
    {
        var driver = await FindMineAsync(driverId, allowSuspended: false, cancellationToken);
        if (driver.IsFailure)
        {
            return driver.Error;
        }

        if (active)
        {
            driver.Value.Activate();
        }
        else
        {
            driver.Value.Deactivate();
        }

        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(driver.Value, cancellationToken);
    }

    private async Task<Result<Driver>> FindMineAsync(Guid driverId, bool allowSuspended, CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var driver = await db.Drivers.SingleOrDefaultAsync(existing => existing.Id == driverId && existing.OwnerId == owner.Value.Id, cancellationToken);
        return driver is null ? FleetErrors.DriverNotFound : driver;
    }

    private async Task<DriverResponse> ToResponseAsync(Driver driver, CancellationToken cancellationToken) =>
        ToResponse(driver, await LoadDocumentsAsync([driver.Id], cancellationToken));

    private DriverResponse ToResponse(Driver driver, ILookup<Guid, FleetDocument> documents) =>
        driver.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForDriver(), documents[driver.Id], Today()));

    private async Task<ILookup<Guid, FleetDocument>> LoadDocumentsAsync(IReadOnlyCollection<Guid> driverIds, CancellationToken cancellationToken) =>
        (await db.Documents.AsNoTracking()
            .Where(document => document.Subject == DocumentSubject.Driver && driverIds.Contains(document.SubjectId))
            .ToListAsync(cancellationToken)).ToLookup(document => document.SubjectId);

    private DateOnly Today() => DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
}

internal sealed class RegisterDriverValidator : AbstractValidator<RegisterDriverRequest>
{
    public RegisterDriverValidator()
    {
        RuleFor(request => request.FullName).NotEmpty().MaximumLength(150);
        RuleFor(request => PayaniRules.NormalizeSriLankaPhone(request.PhoneNumber ?? string.Empty)).SriLankaMobile().OverridePropertyName(nameof(RegisterDriverRequest.PhoneNumber));
        RuleFor(request => request.NicNumber).SriLankaNic();
        RuleFor(request => request.LicenceNumber).NotEmpty().MaximumLength(20);
    }
}

internal sealed class RenewLicenceValidator : AbstractValidator<RenewLicenceRequest>
{
    public RenewLicenceValidator()
    {
        RuleFor(request => request.LicenceNumber).NotEmpty().MaximumLength(20);
    }
}
