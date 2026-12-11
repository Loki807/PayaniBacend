using Payani.BuildingBlocks.Contracts.Events;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Common;

public sealed record BankAccountDto(string BankName, string BranchName, string AccountName, string AccountNumber);

public sealed record OwnerResponse(
    Guid Id,
    Guid UserId,
    OwnerType OwnerType,
    string BusinessName,
    string ContactName,
    string PhoneNumber,
    string? Email,
    string NicNumber,
    string? BusinessRegistrationNumber,
    string Address,
    string City,
    BankAccountDto? BankAccount,
    ReviewStatus Status,
    string? ReviewNote,
    DateTime CreatedAt,
    IReadOnlyList<DocumentType> MissingDocuments);

public sealed record VehicleResponse(
    Guid Id,
    Guid OwnerId,
    string RegistrationNumber,
    BuildingBlocks.Contracts.Common.VehicleType VehicleType,
    string Make,
    string Model,
    int YearOfManufacture,
    int SeatCount,
    bool HasAirConditioning,
    string? Features,
    string? RoutePermitNumber,
    Guid? DefaultSeatLayoutId,
    ReviewStatus Status,
    string? ReviewNote,
    DateTime CreatedAt,
    IReadOnlyList<DocumentType> MissingDocuments);

public sealed record DriverResponse(
    Guid Id,
    Guid OwnerId,
    Guid? UserId,
    string FullName,
    string PhoneNumber,
    string NicNumber,
    string LicenceNumber,
    DateOnly LicenceExpiresOn,
    bool IsActive,
    ReviewStatus Status,
    string? ReviewNote,
    DateTime CreatedAt,
    IReadOnlyList<DocumentType> MissingDocuments);

public sealed record DocumentResponse(
    Guid Id,
    DocumentSubject Subject,
    Guid SubjectId,
    DocumentType DocumentType,
    string FileName,
    string ContentType,
    long SizeBytes,
    string? DocumentNumber,
    DateOnly? ExpiresOn,
    DocumentStatus Status,
    string? RejectionReason,
    DateTime UploadedAt,
    bool IsExpired);

internal static class FleetMapping
{
    /// <summary>The payee copy Payment Service keeps for weekly payouts.</summary>
    public static OwnerPayeeUpdated ToPayeeUpdated(this Owner owner) => new(
        owner.Id,
        owner.UserId,
        owner.BusinessName,
        owner.PhoneNumber,
        owner.BankAccount?.BankName,
        owner.BankAccount?.BranchName,
        owner.BankAccount?.AccountName,
        owner.BankAccount?.AccountNumber);

    public static OwnerResponse ToResponse(this Owner owner, IReadOnlyList<DocumentType> missing) => new(
        owner.Id, owner.UserId, owner.OwnerType, owner.BusinessName, owner.ContactName, owner.PhoneNumber, owner.Email,
        owner.NicNumber, owner.BusinessRegistrationNumber, owner.Address, owner.City,
        owner.BankAccount is { } bank ? new BankAccountDto(bank.BankName, bank.BranchName, bank.AccountName, MaskAccount(bank.AccountNumber)) : null,
        owner.Status, owner.ReviewNote, owner.CreatedAt, missing);

    public static VehicleResponse ToResponse(this Vehicle vehicle, IReadOnlyList<DocumentType> missing) => new(
        vehicle.Id, vehicle.OwnerId, vehicle.RegistrationNumber, vehicle.VehicleType, vehicle.Make, vehicle.Model,
        vehicle.YearOfManufacture, vehicle.SeatCount, vehicle.HasAirConditioning, vehicle.Features, vehicle.RoutePermitNumber,
        vehicle.DefaultSeatLayoutId, vehicle.Status, vehicle.ReviewNote, vehicle.CreatedAt, missing);

    public static DriverResponse ToResponse(this Driver driver, IReadOnlyList<DocumentType> missing) => new(
        driver.Id, driver.OwnerId, driver.UserId, driver.FullName, driver.PhoneNumber, driver.NicNumber, driver.LicenceNumber,
        driver.LicenceExpiresOn, driver.IsActive, driver.Status, driver.ReviewNote, driver.CreatedAt, missing);

    public static DocumentResponse ToResponse(this FleetDocument document, DateOnly today) => new(
        document.Id, document.Subject, document.SubjectId, document.DocumentType, document.FileName, document.ContentType,
        document.SizeBytes, document.DocumentNumber, document.ExpiresOn, document.Status, document.RejectionReason,
        document.CreatedAt, document.IsExpired(today));

    /// <summary>Only the last 4 digits leave the service; Finance sees the full number in payout exports (Phase 8).</summary>
    public static string MaskAccount(string accountNumber) =>
        accountNumber.Length <= 4 ? accountNumber : new string('*', accountNumber.Length - 4) + accountNumber[^4..];
}
