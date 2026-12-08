using Payani.BuildingBlocks.Domain;

namespace Payani.Fleet.Domain;

/// <summary>Shared approval workflow for owners, vehicles and drivers: an admin approves or rejects after checking documents.</summary>
public abstract class Reviewable : AggregateRoot
{
    protected Reviewable()
    {
    }

    protected Reviewable(Guid id)
        : base(id)
    {
        Status = ReviewStatus.PendingReview;
    }

    public ReviewStatus Status { get; protected set; }

    public Guid? ReviewedBy { get; private set; }

    public DateTime? ReviewedAt { get; private set; }

    public string? ReviewNote { get; private set; }

    public bool IsApproved => Status == ReviewStatus.Approved;

    public virtual void Approve(Guid adminUserId, DateTime utcNow)
    {
        if (Status == ReviewStatus.Approved)
        {
            return;
        }

        Status = ReviewStatus.Approved;
        SetReview(adminUserId, utcNow, null);
    }

    public void Reject(Guid adminUserId, string reason, DateTime utcNow)
    {
        RequireReason(reason);
        Status = ReviewStatus.Rejected;
        SetReview(adminUserId, utcNow, reason.Trim());
    }

    public void Suspend(Guid adminUserId, string reason, DateTime utcNow)
    {
        RequireReason(reason);
        if (Status != ReviewStatus.Approved)
        {
            throw new DomainException("fleet.suspend_not_approved", "Only approved records can be suspended.");
        }

        Status = ReviewStatus.Suspended;
        SetReview(adminUserId, utcNow, reason.Trim());
    }

    /// <summary>Changed details must be checked again.</summary>
    protected void ResubmitForReview()
    {
        if (Status is ReviewStatus.Rejected)
        {
            Status = ReviewStatus.PendingReview;
        }
    }

    private void SetReview(Guid adminUserId, DateTime utcNow, string? note)
    {
        ReviewedBy = adminUserId;
        ReviewedAt = utcNow;
        ReviewNote = note;
    }

    private static void RequireReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("fleet.reason_required", "Give a reason so the owner knows what to fix.");
        }
    }
}
