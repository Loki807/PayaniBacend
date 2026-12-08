using Payani.BuildingBlocks.Domain;

namespace Payani.Identity.Domain.Audit;

/// <summary>
/// One admin action, kept forever: who did what to which record. Identity writes its own admin actions here;
/// from Phase 3 the other services send theirs.
/// </summary>
public sealed class AuditLogEntry : Entity
{
    private AuditLogEntry()
    {
        Action = string.Empty;
        EntityType = string.Empty;
        EntityId = string.Empty;
        Service = string.Empty;
    }

    public AuditLogEntry(Guid? actorUserId, string? actorPhone, string service, string action, string entityType, string entityId, string? details, string? ipAddress, DateTime occurredAtUtc)
        : base(Guid.NewGuid())
    {
        ActorUserId = actorUserId;
        ActorPhone = actorPhone;
        Service = service;
        Action = action;
        EntityType = entityType;
        EntityId = entityId;
        Details = details;
        IpAddress = ipAddress;
        OccurredAt = occurredAtUtc;
    }

    public Guid? ActorUserId { get; private set; }

    public string? ActorPhone { get; private set; }

    public string Service { get; private set; }

    /// <summary>Short verb, for example user.block or owner.approve.</summary>
    public string Action { get; private set; }

    public string EntityType { get; private set; }

    public string EntityId { get; private set; }

    /// <summary>JSON with the changed values.</summary>
    public string? Details { get; private set; }

    public string? IpAddress { get; private set; }

    public DateTime OccurredAt { get; private set; }
}
