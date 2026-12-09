using Payani.BuildingBlocks.Contracts.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Common;

/// <summary>Which documents each owner, vehicle and driver needs before an admin can approve it.</summary>
public static class DocumentRules
{
    private static readonly Dictionary<DocumentSubject, DocumentType[]> Allowed = new()
    {
        [DocumentSubject.Owner] = [DocumentType.NationalIdentityCard, DocumentType.BusinessRegistration, DocumentType.Other],
        [DocumentSubject.Vehicle] = [DocumentType.VehicleRegistration, DocumentType.RoutePermit, DocumentType.Insurance, DocumentType.RevenueLicence, DocumentType.VehiclePhoto, DocumentType.Other],
        [DocumentSubject.Driver] = [DocumentType.DrivingLicence, DocumentType.NationalIdentityCard, DocumentType.Other],
    };

    public static bool IsAllowed(DocumentSubject subject, DocumentType type) => Allowed[subject].Contains(type);

    public static IReadOnlyList<DocumentType> RequiredForOwner(OwnerType ownerType) =>
        ownerType == OwnerType.Company
            ? [DocumentType.NationalIdentityCard, DocumentType.BusinessRegistration]
            : [DocumentType.NationalIdentityCard];

    /// <summary>Buses run on fixed routes and also need a route permit from the transport authority.</summary>
    public static IReadOnlyList<DocumentType> RequiredForVehicle(VehicleType vehicleType) =>
        vehicleType == VehicleType.Bus
            ? [DocumentType.VehicleRegistration, DocumentType.Insurance, DocumentType.RevenueLicence, DocumentType.RoutePermit]
            : [DocumentType.VehicleRegistration, DocumentType.Insurance, DocumentType.RevenueLicence];

    public static IReadOnlyList<DocumentType> RequiredForDriver() => [DocumentType.DrivingLicence, DocumentType.NationalIdentityCard];

    /// <summary>Required types that have no accepted, unexpired document.</summary>
    public static IReadOnlyList<DocumentType> Missing(IEnumerable<DocumentType> required, IEnumerable<FleetDocument> documents, DateOnly today)
    {
        var valid = documents.Where(document => document.Status == DocumentStatus.Accepted && !document.IsExpired(today))
            .Select(document => document.DocumentType)
            .ToHashSet();
        return required.Where(type => !valid.Contains(type)).ToList();
    }
}
