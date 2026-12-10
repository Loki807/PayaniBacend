using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Application.Paging;
using Payani.BuildingBlocks.Application.Results;
using Payani.BuildingBlocks.Application.Validation;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Campaigns;

public sealed record CampaignText(string En, string Ta, string Si);

/// <summary>
/// A push or SMS campaign. Title is the push title (not used for SMS). English is required; an empty Tamil or
/// Sinhala text falls back to English for those people.
/// </summary>
public sealed record CampaignRequest(
    string Name,
    NotificationChannel Channel,
    CampaignAudience Audience,
    Guid? RouteId,
    CampaignText Title,
    CampaignText Body);

public sealed record ScheduleCampaignRequest(DateTime ScheduledAt);

public sealed record AudienceCountRequest(NotificationChannel Channel, CampaignAudience Audience, Guid? RouteId);

public sealed record AudienceCountResponse(int Recipients);

public sealed record CampaignResponse(
    Guid Id,
    string Name,
    NotificationChannel Channel,
    CampaignAudience Audience,
    Guid? RouteId,
    CampaignText Title,
    CampaignText Body,
    CampaignStatus Status,
    DateTime? ScheduledAt,
    int RecipientCount,
    int SentCount,
    int FailedCount,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? CompletedAt);

/// <summary>Push and SMS campaigns for the admin panel: draft, audience size, schedule or send now, cancel.</summary>
public sealed class CampaignService(
    INotificationDbContext db,
    CampaignAudienceQuery audience,
    IValidator<CampaignRequest> validator,
    TimeProvider time)
{
    /// <summary>Campaigns can be scheduled at most this far ahead.</summary>
    public const int MaxDaysAhead = 60;

    public async Task<PagedResult<CampaignResponse>> ListAsync(CampaignStatus? status, PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Campaigns.AsNoTracking();
        if (status is { } wanted)
        {
            query = query.Where(campaign => campaign.Status == wanted);
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(campaign => campaign.CreatedAt).Skip(page.Skip).Take(page.PageSize).ToListAsync(cancellationToken);
        return new PagedResult<CampaignResponse>(items.Select(ToResponse).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<Result<CampaignResponse>> GetAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.AsNoTracking().FirstOrDefaultAsync(item => item.Id == campaignId, cancellationToken);
        return campaign is null ? NotificationErrors.CampaignNotFound : ToResponse(campaign);
    }

    public async Task<Result<CampaignResponse>> CreateAsync(CampaignRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var campaign = new Campaign(request.Name.Trim(), request.Channel, request.Audience, request.RouteId, Title(request), Body(request), null);
        db.Campaigns.Add(campaign);
        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(campaign);
    }

    public async Task<Result<CampaignResponse>> UpdateAsync(Guid campaignId, CampaignRequest request, CancellationToken cancellationToken)
    {
        if (await validator.ValidateToErrorAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await ChangeAsync(campaignId, campaign =>
        {
            if (campaign.Channel != request.Channel)
            {
                return NotificationErrors.CampaignChannelFixed;
            }

            campaign.Update(request.Name.Trim(), request.Audience, request.RouteId, Title(request), Body(request));
            return Result.Success();
        }, cancellationToken);
    }

    public Task<Result<CampaignResponse>> ScheduleAsync(Guid campaignId, ScheduleCampaignRequest request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var at = DateTime.SpecifyKind(request.ScheduledAt.ToUniversalTime(), DateTimeKind.Utc);
        if (at <= now.AddMinutes(1) || at > now.AddDays(MaxDaysAhead))
        {
            return Task.FromResult<Result<CampaignResponse>>(NotificationErrors.CampaignTime);
        }

        return ChangeAsync(campaignId, campaign =>
        {
            campaign.Schedule(at);
            return Result.Success();
        }, cancellationToken);
    }

    /// <summary>Schedules the campaign for now: the sending job picks it up within a minute.</summary>
    public Task<Result<CampaignResponse>> SendNowAsync(Guid campaignId, CancellationToken cancellationToken) =>
        ChangeAsync(campaignId, campaign =>
        {
            campaign.Schedule(time.GetUtcNow().UtcDateTime);
            return Result.Success();
        }, cancellationToken);

    public Task<Result<CampaignResponse>> UnscheduleAsync(Guid campaignId, CancellationToken cancellationToken) =>
        ChangeAsync(campaignId, campaign =>
        {
            campaign.Unschedule();
            return Result.Success();
        }, cancellationToken);

    public Task<Result<CampaignResponse>> CancelAsync(Guid campaignId, CancellationToken cancellationToken) =>
        ChangeAsync(campaignId, campaign =>
        {
            campaign.Cancel();
            return Result.Success();
        }, cancellationToken);

    public async Task<Result<AudienceCountResponse>> CountAsync(AudienceCountRequest request, CancellationToken cancellationToken)
    {
        if (request.Channel is not (NotificationChannel.Sms or NotificationChannel.Push))
        {
            return NotificationErrors.CampaignChannel;
        }

        if (request.Audience == CampaignAudience.CustomersOfRoute && request.RouteId is null)
        {
            return NotificationErrors.CampaignRoute;
        }

        return new AudienceCountResponse(await audience.CountAsync(request.Channel, request.Audience, request.RouteId, cancellationToken));
    }

    private async Task<Result<CampaignResponse>> ChangeAsync(Guid campaignId, Func<Campaign, Result> change, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.FirstOrDefaultAsync(item => item.Id == campaignId, cancellationToken);
        if (campaign is null)
        {
            return NotificationErrors.CampaignNotFound;
        }

        var result = change(campaign);
        if (result.IsFailure)
        {
            return result.Error;
        }

        await db.SaveChangesAsync(cancellationToken);
        return ToResponse(campaign);
    }

    private static LocalizedText Title(CampaignRequest request) =>
        request.Channel == NotificationChannel.Sms
            ? new LocalizedText(string.Empty, string.Empty, string.Empty)
            : new LocalizedText(Clean(request.Title.En), Clean(request.Title.Ta), Clean(request.Title.Si));

    private static LocalizedText Body(CampaignRequest request) => new(Clean(request.Body.En), Clean(request.Body.Ta), Clean(request.Body.Si));

    private static string Clean(string? text) => text?.Trim() ?? string.Empty;

    private static CampaignResponse ToResponse(Campaign campaign) => new(
        campaign.Id,
        campaign.Name,
        campaign.Channel,
        campaign.Audience,
        campaign.RouteId,
        new CampaignText(campaign.TitleEn, campaign.TitleTa, campaign.TitleSi),
        new CampaignText(campaign.BodyEn, campaign.BodyTa, campaign.BodySi),
        campaign.Status,
        campaign.ScheduledAt,
        campaign.RecipientCount,
        campaign.SentCount,
        campaign.FailedCount,
        campaign.CreatedAt,
        campaign.CreatedBy,
        campaign.CompletedAt);
}

internal sealed class CampaignRequestValidator : AbstractValidator<CampaignRequest>
{
    /// <summary>Two SMS parts: 153 plain characters a part in English, 67 Unicode characters in Tamil and Sinhala.</summary>
    public const int SmsMaxLengthEnglish = 306;
    public const int SmsMaxLengthUnicode = 134;
    public const int PushTitleMaxLength = 65;
    public const int PushBodyMaxLength = 178;

    public CampaignRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Channel).Must(channel => channel is NotificationChannel.Sms or NotificationChannel.Push)
            .WithMessage("Campaigns are sent by SMS or push.");
        RuleFor(request => request.Audience).IsInEnum();
        RuleFor(request => request.RouteId).NotNull().When(request => request.Audience == CampaignAudience.CustomersOfRoute)
            .WithMessage("Choose a route for this audience.");
        RuleFor(request => request.Title).NotNull();
        RuleFor(request => request.Body).NotNull();
        RuleFor(request => request.Body.En).NotEmpty().When(request => request.Body is not null).WithName("Body (English)");

        When(request => request.Channel == NotificationChannel.Sms && request.Body is not null, () =>
        {
            RuleFor(request => request.Body.En).MaximumLength(SmsMaxLengthEnglish);
            RuleFor(request => request.Body.Ta).MaximumLength(SmsMaxLengthUnicode);
            RuleFor(request => request.Body.Si).MaximumLength(SmsMaxLengthUnicode);
        });

        When(request => request.Channel == NotificationChannel.Push && request.Body is not null && request.Title is not null, () =>
        {
            RuleFor(request => request.Title.En).NotEmpty().MaximumLength(PushTitleMaxLength).WithName("Title (English)");
            RuleFor(request => request.Title.Ta).MaximumLength(PushTitleMaxLength);
            RuleFor(request => request.Title.Si).MaximumLength(PushTitleMaxLength);
            RuleFor(request => request.Body.En).MaximumLength(PushBodyMaxLength);
            RuleFor(request => request.Body.Ta).MaximumLength(PushBodyMaxLength);
            RuleFor(request => request.Body.Si).MaximumLength(PushBodyMaxLength);
        });
    }
}
