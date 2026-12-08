namespace Payani.BuildingBlocks.Domain;

/// <summary>Audit columns: CreatedAt, CreatedBy, UpdatedAt, UpdatedBy (UTC).</summary>
public interface IAuditable
{
    DateTime CreatedAt { get; }

    string? CreatedBy { get; }

    DateTime? UpdatedAt { get; }

    string? UpdatedBy { get; }

    void MarkCreated(DateTime utcNow, string? userId);

    void MarkUpdated(DateTime utcNow, string? userId);
}
