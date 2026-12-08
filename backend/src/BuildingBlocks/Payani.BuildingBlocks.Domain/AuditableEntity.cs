namespace Payani.BuildingBlocks.Domain;

/// <summary>
/// Entity with audit columns and soft delete. The audit values are set by the EF Core interceptor, never by hand.
/// All timestamps are UTC.
/// </summary>
public abstract class AuditableEntity : Entity, IAuditable, ISoftDeletable
{
    protected AuditableEntity()
    {
    }

    protected AuditableEntity(Guid id)
        : base(id)
    {
    }

    public DateTime CreatedAt { get; private set; }

    public string? CreatedBy { get; private set; }

    public DateTime? UpdatedAt { get; private set; }

    public string? UpdatedBy { get; private set; }

    public bool IsDeleted { get; private set; }

    public DateTime? DeletedAt { get; private set; }

    public string? DeletedBy { get; private set; }

    void IAuditable.MarkCreated(DateTime utcNow, string? userId)
    {
        CreatedAt = utcNow;
        CreatedBy = userId;
    }

    void IAuditable.MarkUpdated(DateTime utcNow, string? userId)
    {
        UpdatedAt = utcNow;
        UpdatedBy = userId;
    }

    void ISoftDeletable.MarkDeleted(DateTime utcNow, string? userId)
    {
        IsDeleted = true;
        DeletedAt = utcNow;
        DeletedBy = userId;
    }

    void ISoftDeletable.Restore()
    {
        IsDeleted = false;
        DeletedAt = null;
        DeletedBy = null;
    }
}
