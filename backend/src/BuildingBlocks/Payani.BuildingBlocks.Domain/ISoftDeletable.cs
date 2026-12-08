namespace Payani.BuildingBlocks.Domain;

/// <summary>Rows are never physically deleted; a global query filter hides deleted rows.</summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; }

    DateTime? DeletedAt { get; }

    string? DeletedBy { get; }

    void MarkDeleted(DateTime utcNow, string? userId);

    void Restore();
}
