using Payani.BuildingBlocks.Domain;

namespace Payani.Fleet.Domain;

/// <summary>
/// An uploaded document or photo (NIC, route permit, insurance, revenue licence, driving licence, vehicle photo).
/// The file itself is in blob storage; this row keeps its location and review result.
/// </summary>
public sealed class FleetDocument : AuditableEntity
{
    private FleetDocument()
    {
        StoragePath = string.Empty;
        FileName = string.Empty;
        ContentType = string.Empty;
    }

    public FleetDocument(Guid ownerId, DocumentSubject subject, Guid subjectId, DocumentType type, string storagePath, string fileName, string contentType, long sizeBytes, string? documentNumber, DateOnly? expiresOn)
        : base(Guid.NewGuid())
    {
        if (sizeBytes is <= 0 or > 10 * 1024 * 1024)
        {
            throw new DomainException("document.size", "Documents must be smaller than 10 MB.");
        }

        OwnerId = ownerId;
        Subject = subject;
        SubjectId = subjectId;
        DocumentType = type;
        StoragePath = storagePath;
        FileName = fileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        DocumentNumber = documentNumber;
        ExpiresOn = expiresOn;
        Status = DocumentStatus.Pending;
    }

    public Guid OwnerId { get; private set; }

    public DocumentSubject Subject { get; private set; }

    /// <summary>Id of the owner, vehicle or driver this document belongs to.</summary>
    public Guid SubjectId { get; private set; }

    public DocumentType DocumentType { get; private set; }

    public string StoragePath { get; private set; }

    public string FileName { get; private set; }

    public string ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public string? DocumentNumber { get; private set; }

    public DateOnly? ExpiresOn { get; private set; }

    public DocumentStatus Status { get; private set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTime? ReviewedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public void Accept(Guid adminUserId, DateTime utcNow)
    {
        Status = DocumentStatus.Accepted;
        ReviewedBy = adminUserId;
        ReviewedAt = utcNow;
        RejectionReason = null;
    }

    public void Reject(Guid adminUserId, string reason, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("document.reason_required", "Give a reason for rejecting the document.");
        }

        Status = DocumentStatus.Rejected;
        ReviewedBy = adminUserId;
        ReviewedAt = utcNow;
        RejectionReason = reason.Trim();
    }

    public bool IsExpired(DateOnly today) => ExpiresOn is { } expires && expires < today;
}
