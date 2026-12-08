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
