using Payani.BuildingBlocks.Application.Results;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Common;

public static class FleetErrors
{
    public static readonly Error NotAnOwner = Error.NotFound("owner.not_registered", "Register as an owner first.");
    public static readonly Error AlreadyOwner = Error.Conflict("owner.already_registered", "You are already registered as an owner.");
    public static readonly Error OwnerNotFound = Error.NotFound("owner.not_found", "Owner was not found.");
    public static readonly Error VehicleNotFound = Error.NotFound("vehicle.not_found", "Vehicle was not found.");
    public static readonly Error DriverNotFound = Error.NotFound("driver.not_found", "Driver was not found.");
    public static readonly Error DocumentNotFound = Error.NotFound("document.not_found", "Document was not found.");
    public static readonly Error PlateTaken = Error.Conflict("vehicle.plate_taken", "A vehicle with this registration number is already on Payani.");
    public static readonly Error DriverPhoneTaken = Error.Conflict("driver.phone_taken", "You already have a driver with this phone number.");
    public static readonly Error OwnerNotApproved = Error.BusinessRule("owner.not_approved", "The owner must be approved first.");
    public static readonly Error OwnerSuspended = Error.Forbidden("owner.suspended", "This owner account is suspended. Please contact Payani support.");
    public static readonly Error FileTypeNotAllowed = Error.BusinessRule("document.file_type", "Upload a PDF, JPEG, PNG or WebP file.");
    public static readonly Error FileEmpty = Error.BusinessRule("document.empty", "The file is empty.");

    public static Error WrongDocumentType(DocumentSubject subject, DocumentType type) =>
        Error.BusinessRule("document.wrong_type", $"A {type} document cannot be attached to a {subject.ToString().ToLowerInvariant()}.");

    public static Error DocumentsMissing(IReadOnlyCollection<DocumentType> missing) =>
        new("fleet.documents_missing", $"Accept these documents first: {string.Join(", ", missing)}.", ErrorType.BusinessRule,
            new Dictionary<string, string[]> { ["missingDocuments"] = missing.Select(type => type.ToString()).ToArray() });
}
