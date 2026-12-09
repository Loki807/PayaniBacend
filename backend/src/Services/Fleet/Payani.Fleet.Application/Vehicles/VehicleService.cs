using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Vehicles;

public sealed record RegisterVehicleRequest(
    string RegistrationNumber,
    VehicleType VehicleType,
    string Make,
    string Model,
    int YearOfManufacture,
    int SeatCount,
    bool HasAirConditioning,
    string? Features,
    string? RoutePermitNumber,
    Guid? DefaultSeatLayoutId);

public sealed record UpdateVehicleRequest(
    string Make,
    string Model,
    int YearOfManufacture,
    int SeatCount,
    bool HasAirConditioning,
    string? Features,
    string? RoutePermitNumber,
    Guid? DefaultSeatLayoutId);

/// <summary>An owner's own vehicles. Owners never see other owners' vehicles.</summary>
public sealed class VehicleService(
    IFleetDbContext db,
    OwnerContext ownerContext,
    TimeProvider time,
    IValidator<RegisterVehicleRequest> registerValidator,
    IValidator<UpdateVehicleRequest> updateValidator)
{
    public async Task<Result<IReadOnlyList<VehicleResponse>>> ListMineAsync(CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: true, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var vehicles = await db.Vehicles.AsNoTracking().Where(vehicle => vehicle.OwnerId == owner.Value.Id)
            .OrderBy(vehicle => vehicle.RegistrationNumber).ToListAsync(cancellationToken);
        var documents = await LoadDocumentsAsync(vehicles.Select(vehicle => vehicle.Id).ToList(), cancellationToken);
        return vehicles.Select(vehicle => ToResponse(vehicle, documents)).ToList();
    }

    public async Task<Result<VehicleResponse>> GetMineAsync(Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicle = await FindMineAsync(vehicleId, allowSuspended: true, cancellationToken);
        return vehicle.IsFailure ? vehicle.Error : await ToResponseAsync(vehicle.Value, cancellationToken);
    }

    public async Task<Result<VehicleResponse>> RegisterAsync(RegisterVehicleRequest request, CancellationToken cancellationToken)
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

        var plate = Vehicle.NormalizePlate(request.RegistrationNumber);
        if (await db.Vehicles.AnyAsync(vehicle => vehicle.RegistrationNumber == plate, cancellationToken))
        {
            return FleetErrors.PlateTaken;
        }

        var vehicle = Vehicle.Register(owner.Value.Id, plate, request.VehicleType, request.Make, request.Model, request.YearOfManufacture, request.SeatCount, request.HasAirConditioning);
        vehicle.Update(request.Make, request.Model, request.YearOfManufacture, request.SeatCount, request.HasAirConditioning, request.Features, request.RoutePermitNumber, request.DefaultSeatLayoutId);
        db.Vehicles.Add(vehicle);
        await db.SaveChangesAsync(cancellationToken);
        return vehicle.ToResponse(DocumentRules.RequiredForVehicle(vehicle.VehicleType));
    }

    public async Task<Result<VehicleResponse>> UpdateAsync(Guid vehicleId, UpdateVehicleRequest request, CancellationToken cancellationToken)
    {
        if (await updateValidator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var vehicle = await FindMineAsync(vehicleId, allowSuspended: false, cancellationToken);
        if (vehicle.IsFailure)
        {
            return vehicle.Error;
        }

        vehicle.Value.Update(request.Make, request.Model, request.YearOfManufacture, request.SeatCount, request.HasAirConditioning, request.Features, request.RoutePermitNumber, request.DefaultSeatLayoutId);
        await db.SaveChangesAsync(cancellationToken);
        return await ToResponseAsync(vehicle.Value, cancellationToken);
    }

    private async Task<Result<Vehicle>> FindMineAsync(Guid vehicleId, bool allowSuspended, CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var vehicle = await db.Vehicles.SingleOrDefaultAsync(existing => existing.Id == vehicleId && existing.OwnerId == owner.Value.Id, cancellationToken);
        return vehicle is null ? FleetErrors.VehicleNotFound : vehicle;
    }

    private async Task<VehicleResponse> ToResponseAsync(Vehicle vehicle, CancellationToken cancellationToken) =>
        ToResponse(vehicle, await LoadDocumentsAsync([vehicle.Id], cancellationToken));

    private VehicleResponse ToResponse(Vehicle vehicle, ILookup<Guid, FleetDocument> documents) =>
        vehicle.ToResponse(DocumentRules.Missing(DocumentRules.RequiredForVehicle(vehicle.VehicleType), documents[vehicle.Id], Today()));

    private async Task<ILookup<Guid, FleetDocument>> LoadDocumentsAsync(IReadOnlyCollection<Guid> vehicleIds, CancellationToken cancellationToken) =>
        (await db.Documents.AsNoTracking()
            .Where(document => document.Subject == DocumentSubject.Vehicle && vehicleIds.Contains(document.SubjectId))
            .ToListAsync(cancellationToken)).ToLookup(document => document.SubjectId);

    private DateOnly Today() => DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
}

internal sealed class RegisterVehicleValidator : AbstractValidator<RegisterVehicleRequest>
{
    public RegisterVehicleValidator(TimeProvider time)
    {
        RuleFor(request => request.RegistrationNumber).NotEmpty().MaximumLength(20)
            .Matches(@"^[A-Za-z]{0,3}\s?[A-Za-z]{1,3}\s?-?\s?\d{1,4}$|^\d{2,3}\s?-?\s?\d{4}$")
            .WithMessage("Enter the number plate like NP ND-1234 or 62-1234.");
        RuleFor(request => request.VehicleType).IsInEnum();
        VehicleRules.Apply(this, request => request.Make, request => request.Model, request => request.YearOfManufacture, request => request.SeatCount, request => request.Features, request => request.RoutePermitNumber, time);
    }
}

internal sealed class UpdateVehicleValidator : AbstractValidator<UpdateVehicleRequest>
{
    public UpdateVehicleValidator(TimeProvider time) =>
        VehicleRules.Apply(this, request => request.Make, request => request.Model, request => request.YearOfManufacture, request => request.SeatCount, request => request.Features, request => request.RoutePermitNumber, time);
}

internal static class VehicleRules
{
    public static void Apply<T>(
        AbstractValidator<T> validator,
        System.Linq.Expressions.Expression<Func<T, string>> make,
        System.Linq.Expressions.Expression<Func<T, string>> model,
        System.Linq.Expressions.Expression<Func<T, int>> year,
        System.Linq.Expressions.Expression<Func<T, int>> seats,
        System.Linq.Expressions.Expression<Func<T, string?>> features,
        System.Linq.Expressions.Expression<Func<T, string?>> permit,
        TimeProvider time)
    {
        validator.RuleFor(make).NotEmpty().MaximumLength(60);
        validator.RuleFor(model).NotEmpty().MaximumLength(60);
        validator.RuleFor(year).InclusiveBetween(1970, time.GetUtcNow().Year + 1);
        validator.RuleFor(seats).InclusiveBetween(1, 80);
        validator.RuleFor(features).MaximumLength(300);
        validator.RuleFor(permit).MaximumLength(50);
    }
}
