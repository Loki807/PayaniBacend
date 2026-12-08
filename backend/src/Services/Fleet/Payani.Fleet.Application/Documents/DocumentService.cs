using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Domain;
using Payani.Fleet.Application.Abstractions;
using Payani.Fleet.Application.Common;
using Payani.Fleet.Domain;

namespace Payani.Fleet.Application.Documents;

public sealed record UploadDocumentCommand(
    DocumentSubject Subject,
    Guid SubjectId,
    DocumentType DocumentType,
    string? DocumentNumber,
    DateOnly? ExpiresOn,
    string FileName,
    long SizeBytes,
    Stream Content);

public sealed record DocumentFile(Stream Content, string ContentType, string FileName);

/// <summary>Owners upload documents and photos for themselves, their vehicles and their drivers.</summary>
public sealed class DocumentService(IFleetDbContext db, OwnerContext ownerContext, IDocumentStorage storage, TimeProvider time)
{
    public const long MaxSizeBytes = 10 * 1024 * 1024;

    public async Task<Result<DocumentResponse>> UploadAsync(UploadDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: false, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        if (!DocumentRules.IsAllowed(command.Subject, command.DocumentType))
        {
            return FleetErrors.WrongDocumentType(command.Subject, command.DocumentType);
        }

        if (!await OwnsSubjectAsync(owner.Value.Id, command.Subject, command.SubjectId, cancellationToken))
        {
            return command.Subject switch
            {
                DocumentSubject.Vehicle => FleetErrors.VehicleNotFound,
                DocumentSubject.Driver => FleetErrors.DriverNotFound,
                _ => FleetErrors.OwnerNotFound,
            };
        }

        if (command.SizeBytes <= 0)
        {
            return FleetErrors.FileEmpty;
        }

        if (command.SizeBytes > MaxSizeBytes)
        {
            return Error.BusinessRule("document.size", "Documents must be smaller than 10 MB.");
        }

        // Trust the file's first bytes, not its name or the browser's content type.
        var header = new byte[12];
        var read = await command.Content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        var kind = FileSignature.Detect(header.AsSpan(0, read));
        if (kind is null)
        {
            return FleetErrors.FileTypeNotAllowed;
        }

        using var full = new ConcatenatedStream(header.AsMemory(0, read), command.Content);
        var storagePath = await storage.SaveAsync(owner.Value.Id, kind.Value.Extension, full, cancellationToken);

        var safeName = Path.GetFileName(command.FileName);
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "document" + kind.Value.Extension;
        }

        var document = new FleetDocument(owner.Value.Id, command.Subject, command.SubjectId, command.DocumentType, storagePath,
            safeName.Length > 200 ? safeName[^200..] : safeName, kind.Value.ContentType, command.SizeBytes,
            string.IsNullOrWhiteSpace(command.DocumentNumber) ? null : command.DocumentNumber.Trim(), command.ExpiresOn);
        db.Documents.Add(document);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(storagePath, CancellationToken.None);
            throw;
        }

        return document.ToResponse(Today());
    }

    public async Task<Result<IReadOnlyList<DocumentResponse>>> ListMineAsync(DocumentSubject? subject, Guid? subjectId, CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: true, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var query = db.Documents.AsNoTracking().Where(document => document.OwnerId == owner.Value.Id);
        if (subject is { } wanted)
        {
            query = query.Where(document => document.Subject == wanted);
        }

        if (subjectId is { } id)
        {
            query = query.Where(document => document.SubjectId == id);
        }

        var today = Today();
        var documents = await query.OrderByDescending(document => document.CreatedAt).ToListAsync(cancellationToken);
        return documents.Select(document => document.ToResponse(today)).ToList();
    }

    public async Task<Result<DocumentFile>> OpenMineAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var owner = await ownerContext.RequireOwnerAsync(allowSuspended: true, cancellationToken);
        if (owner.IsFailure)
        {
            return owner.Error;
        }

        var document = await db.Documents.AsNoTracking()
            .SingleOrDefaultAsync(existing => existing.Id == documentId && existing.OwnerId == owner.Value.Id, cancellationToken);
        return document is null ? FleetErrors.DocumentNotFound : await OpenAsync(document, cancellationToken);
    }

    /// <summary>For admins reviewing documents.</summary>
    public async Task<Result<DocumentFile>> OpenAnyAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var document = await db.Documents.AsNoTracking().SingleOrDefaultAsync(existing => existing.Id == documentId, cancellationToken);
        return document is null ? FleetErrors.DocumentNotFound : await OpenAsync(document, cancellationToken);
    }

    private async Task<Result<DocumentFile>> OpenAsync(FleetDocument document, CancellationToken cancellationToken)
    {
        var stream = await storage.OpenAsync(document.StoragePath, cancellationToken);
        return stream is null ? FleetErrors.DocumentNotFound : new DocumentFile(stream, document.ContentType, document.FileName);
    }

    private async Task<bool> OwnsSubjectAsync(Guid ownerId, DocumentSubject subject, Guid subjectId, CancellationToken cancellationToken) => subject switch
    {
        DocumentSubject.Owner => subjectId == ownerId,
        DocumentSubject.Vehicle => await db.Vehicles.AnyAsync(vehicle => vehicle.Id == subjectId && vehicle.OwnerId == ownerId, cancellationToken),
        DocumentSubject.Driver => await db.Drivers.AnyAsync(driver => driver.Id == subjectId && driver.OwnerId == ownerId, cancellationToken),
        _ => false,
    };

    private DateOnly Today() => DateOnly.FromDateTime(SriLankaTime.ToLocal(time.GetUtcNow().UtcDateTime));
}

/// <summary>Recognises the allowed file types from their magic numbers.</summary>
public static class FileSignature
{
    public static (string ContentType, string Extension)? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith("%PDF-"u8))
        {
            return ("application/pdf", ".pdf");
        }

        if (header.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }))
        {
            return ("image/jpeg", ".jpg");
        }

        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return ("image/png", ".png");
        }

        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
        {
            return ("image/webp", ".webp");
        }

        return null;
    }
}

/// <summary>Replays the bytes already read for the signature check, then the rest of the upload.</summary>
internal sealed class ConcatenatedStream(ReadOnlyMemory<byte> head, Stream tail) : Stream
{
    private ReadOnlyMemory<byte> _head = head;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        if (!_head.IsEmpty)
        {
            var length = Math.Min(buffer.Length, _head.Length);
            _head.Span[..length].CopyTo(buffer);
            _head = _head[length..];
            return length;
        }

        return tail.Read(buffer);
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (!_head.IsEmpty)
        {
            var length = Math.Min(buffer.Length, _head.Length);
            _head[..length].CopyTo(buffer);
            _head = _head[length..];
            return length;
        }

        return await tail.ReadAsync(buffer, cancellationToken);
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
