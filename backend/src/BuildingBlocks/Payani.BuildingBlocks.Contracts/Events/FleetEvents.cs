namespace Payani.BuildingBlocks.Contracts.Events;

/// <summary>An admin approved an owner after checking their documents. Published by Fleet Service.</summary>
public sealed record OwnerApproved(
    Guid OwnerId,
    Guid UserId,
    string BusinessName,
    string PhoneNumber,
    Guid ApprovedByAdminId) : IntegrationEvent;

/// <summary>An admin approved a vehicle (permit, insurance and revenue licence checked). Published by Fleet Service.</summary>
public sealed record VehicleApproved(
    Guid VehicleId,
    Guid OwnerId,
    string RegistrationNumber,
    Common.VehicleType VehicleType,
    int SeatCount,
    bool HasAirConditioning,
    Guid ApprovedByAdminId) : IntegrationEvent;

/// <summary>
/// An admin approved a driver. Published by Fleet Service. Identity Service links (or creates) the user with this
/// phone number and gives it the Driver role, so the driver can sign in to the driver app.
/// </summary>
public sealed record DriverApproved(
    Guid DriverId,
    Guid OwnerId,
    string FullName,
    string PhoneNumber,
    Guid ApprovedByAdminId) : IntegrationEvent;

/// <summary>An admin suspended an owner. Trip Service stops selling their trips. Published by Fleet Service.</summary>
public sealed record OwnerSuspended(
    Guid OwnerId,
    Guid UserId,
    string Reason,
    Guid SuspendedByAdminId) : IntegrationEvent;

/// <summary>An admin suspended a vehicle. Trip Service stops scheduling it. Published by Fleet Service.</summary>
public sealed record VehicleSuspended(
    Guid VehicleId,
    Guid OwnerId,
    string Reason,
    Guid SuspendedByAdminId) : IntegrationEvent;

/// <summary>
/// An owner's payee details changed (approval, profile or bank account). Payment Service keeps a copy for weekly
/// payouts; the bank fields are null until the owner adds an account.
/// </summary>
public sealed record OwnerPayeeUpdated(
    Guid OwnerId,
    Guid UserId,
    string BusinessName,
    string PhoneNumber,
    string? BankName,
    string? BranchName,
    string? AccountName,
    string? AccountNumber) : IntegrationEvent;
