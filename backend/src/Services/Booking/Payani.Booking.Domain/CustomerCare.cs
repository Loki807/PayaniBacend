using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Booking.Domain;

/// <summary>A customer's rating (1-5) and comment after a completed trip. One per booking.</summary>
public sealed class Review : AggregateRoot
{
    private Review()
    {
    }

    public Review(Guid bookingId, Guid tripId, Guid ownerId, Guid userId, int rating, string? comment)
        : base(Guid.NewGuid())
    {
        if (rating is < 1 or > 5)
        {
            throw new DomainException("review.rating", "Rating must be 1 to 5 stars.");
        }

        BookingId = bookingId;
        TripId = tripId;
        OwnerId = ownerId;
        UserId = userId;
        Rating = rating;
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        Status = ReviewStatus.Published;
    }

    public Guid BookingId { get; private set; }

    public Guid TripId { get; private set; }

    public Guid OwnerId { get; private set; }

    public Guid UserId { get; private set; }

    public int Rating { get; private set; }

    public string? Comment { get; private set; }

    public string? OwnerReply { get; private set; }

    public ReviewStatus Status { get; private set; }

    public void Reply(string reply) => OwnerReply = reply.Trim();

    public void Hide() => Status = ReviewStatus.Hidden;

    public void Publish() => Status = ReviewStatus.Published;
}

/// <summary>A discount code, for example WELCOME10. Phase 8 adds the admin screens.</summary>
public sealed class PromoCode : AggregateRoot
{
    private PromoCode()
    {
        Code = string.Empty;
        Description = string.Empty;
    }

    public PromoCode(string code, string description, DiscountType type, decimal value, DateTime validFromUtc, DateTime validToUtc, decimal? maxDiscount = null, decimal? minOrderAmount = null, int? usageLimit = null, int perUserLimit = 1, TripType? tripType = null, Guid? routeId = null)
        : base(Guid.NewGuid())
    {
        if (type == DiscountType.Percent && value is <= 0 or > 100)
        {
            throw new DomainException("promo.percent", "A percentage discount must be between 1 and 100.");
        }

        if (validToUtc <= validFromUtc)
        {
            throw new DomainException("promo.dates", "The end must be after the start.");
        }

        Code = code.Trim().ToUpperInvariant();
        Description = description;
        DiscountType = type;
        Value = value;
        ValidFrom = validFromUtc;
        ValidTo = validToUtc;
        MaxDiscount = maxDiscount;
        MinOrderAmount = minOrderAmount;
        UsageLimit = usageLimit;
        PerUserLimit = perUserLimit;
        TripType = tripType;
        RouteId = routeId;
        IsActive = true;
    }

    public string Code { get; private set; }

    public string Description { get; private set; }

    public DiscountType DiscountType { get; private set; }

    public decimal Value { get; private set; }

    public decimal? MaxDiscount { get; private set; }

    public decimal? MinOrderAmount { get; private set; }

    public DateTime ValidFrom { get; private set; }

    public DateTime ValidTo { get; private set; }

    public int? UsageLimit { get; private set; }

    public int PerUserLimit { get; private set; }

    public int UsedCount { get; private set; }

    public TripType? TripType { get; private set; }

    public Guid? RouteId { get; private set; }

    public bool IsActive { get; private set; }

    /// <summary>Discount for an order of <paramref name="orderAmount"/>, or 0 when the code does not apply.</summary>
    public decimal DiscountFor(decimal orderAmount, TripType tripType, Guid routeId, DateTime utcNow)
    {
        var applies = IsActive
            && utcNow >= ValidFrom && utcNow <= ValidTo
            && (UsageLimit is null || UsedCount < UsageLimit)
            && (MinOrderAmount is null || orderAmount >= MinOrderAmount)
            && (TripType is null || TripType == tripType)
            && (RouteId is null || RouteId == routeId);
        if (!applies)
        {
            return 0m;
        }

        var discount = DiscountType == DiscountType.Percent ? orderAmount * Value / 100m : Value;
        if (MaxDiscount is { } cap)
        {
            discount = Math.Min(discount, cap);
        }

        return decimal.Round(Math.Min(discount, orderAmount), 2);
    }

    public void RecordUse() => UsedCount++;

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;

    /// <summary>Changes what an admin may change after launch; the code, type and value stay fixed once used.</summary>
    public void Update(string description, DateTime validToUtc, decimal? maxDiscount, int? usageLimit, int perUserLimit)
    {
        if (validToUtc <= ValidFrom)
        {
            throw new DomainException("promo.dates", "The end must be after the start.");
        }

        if (usageLimit is { } limit && limit < UsedCount)
        {
            throw new DomainException("promo.limit", "The usage limit cannot be lower than the times the code was already used.");
        }

        Description = description;
        ValidTo = validToUtc;
        MaxDiscount = maxDiscount;
        UsageLimit = usageLimit;
        PerUserLimit = perUserLimit;
    }
}

/// <summary>One use of a promo code by a booking.</summary>
public sealed class PromoRedemption : Entity
{
    private PromoRedemption()
    {
    }

    public PromoRedemption(Guid promoCodeId, Guid bookingId, Guid userId, decimal discountAmount, DateTime redeemedAtUtc)
        : base(Guid.NewGuid())
    {
        PromoCodeId = promoCodeId;
        BookingId = bookingId;
        UserId = userId;
        DiscountAmount = discountAmount;
        RedeemedAt = redeemedAtUtc;
    }

    public Guid PromoCodeId { get; private set; }

    public Guid BookingId { get; private set; }

    public Guid UserId { get; private set; }

    public decimal DiscountAmount { get; private set; }

    public DateTime RedeemedAt { get; private set; }
}

/// <summary>A complaint or support request, handled by the Support team in the admin panel.</summary>
public sealed class SupportTicket : AggregateRoot
{
    private SupportTicket()
    {
        Subject = string.Empty;
        Message = string.Empty;
        Reference = string.Empty;
    }

    public SupportTicket(string reference, Guid userId, Guid? bookingId, TicketCategory category, string subject, string message, TicketPriority priority = TicketPriority.Normal)
        : base(Guid.NewGuid())
    {
        Reference = reference;
        UserId = userId;
        BookingId = bookingId;
        Category = category;
        Subject = subject.Trim();
        Message = message.Trim();
        Priority = priority;
        Status = TicketStatus.Open;
    }

    /// <summary>For example ST-202612-00042.</summary>
    public string Reference { get; private set; }

    public Guid UserId { get; private set; }

    public Guid? BookingId { get; private set; }

    public TicketCategory Category { get; private set; }

    public string Subject { get; private set; }

    public string Message { get; private set; }

    public TicketPriority Priority { get; private set; }

    public TicketStatus Status { get; private set; }

    public Guid? AssignedToUserId { get; private set; }

    public string? Resolution { get; private set; }

    public DateTime? ResolvedAt { get; private set; }

    public void Assign(Guid adminUserId)
    {
        AssignedToUserId = adminUserId;
        if (Status == TicketStatus.Open)
        {
            Status = TicketStatus.InProgress;
        }
    }

    public void Resolve(string resolution, DateTime utcNow)
    {
        Resolution = resolution.Trim();
        ResolvedAt = utcNow;
        Status = TicketStatus.Resolved;
    }

    public void Close() => Status = TicketStatus.Closed;
}
