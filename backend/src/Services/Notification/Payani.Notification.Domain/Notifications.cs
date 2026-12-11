using System.Text.RegularExpressions;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Domain;

namespace Payani.Notification.Domain;

public enum NotificationChannel
{
    Sms = 1,
    Push = 2,
    Email = 3,
}

public enum MessageStatus
{
    Queued = 1,
    Sent = 2,
    Delivered = 3,
    Failed = 4,
}

public enum DevicePlatform
{
    Android = 1,
    Ios = 2,
}

public enum CampaignAudience
{
    AllCustomers = 1,
    AllDrivers = 2,
    AllOwners = 3,
    CustomersOfRoute = 4,
}

public enum CampaignStatus
{
    Draft = 1,
    Scheduled = 2,
    Sending = 3,
    Sent = 4,
    Cancelled = 5,
}

/// <summary>Well-known template keys used by the services.</summary>
public static class TemplateKeys
{
    public const string OtpLogin = "otp.login";
    public const string BookingConfirmed = "booking.confirmed";
    public const string BookingCancelled = "booking.cancelled";
    public const string TripReminder = "trip.reminder";
    public const string TripStarted = "trip.started";
    public const string HireQuote = "hire.quote";
    public const string PayoutPaid = "payout.paid";
}

/// <summary>
/// A message text for one key, channel and language. Placeholders are written {{name}} and filled by <see cref="Render"/>.
/// Admins can edit the text; the key, channel and language never change.
/// </summary>
public sealed partial class NotificationTemplate : AuditableEntity
{
    private NotificationTemplate()
    {
    }

    public NotificationTemplate(string key, NotificationChannel channel, Language language, string? subject, string body)
        : base(Guid.NewGuid())
    {
        Key = key;
        Channel = channel;
        Language = language;
        Update(subject, body, isActive: true);
    }

    public string Key { get; private set; } = string.Empty;

    public NotificationChannel Channel { get; private set; }

    public Language Language { get; private set; }

    /// <summary>Push title or e-mail subject. Not used for SMS.</summary>
    public string? Subject { get; private set; }

    public string Body { get; private set; } = string.Empty;

    public bool IsActive { get; private set; }

    public void Update(string? subject, string body, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new DomainException("template.body", "A template needs a body.");
        }

        Subject = string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
        Body = body.Trim();
        IsActive = isActive;
    }

    /// <summary>Fills {{placeholders}}; unknown placeholders are left empty so a missing value never leaks braces to users.</summary>
    public static string Render(string text, IReadOnlyDictionary<string, string> values) =>
        Placeholder().Replace(text, match => values.TryGetValue(match.Groups[1].Value, out var value) ? value : string.Empty);

    /// <summary>The placeholder names used in <paramref name="text"/>, in order of appearance.</summary>
    public static IEnumerable<string> PlaceholdersIn(string text) =>
        Placeholder().Matches(text).Select(match => match.Groups[1].Value);

    [GeneratedRegex(@"\{\{\s*([a-zA-Z0-9_]+)\s*\}\}")]
    private static partial Regex Placeholder();
}

/// <summary>Log of every message sent (SMS, push, e-mail), for support and delivery reports.</summary>
public sealed class NotificationMessage : Entity
{
    private NotificationMessage()
    {
    }

    public NotificationMessage(Guid? userId, NotificationChannel channel, string recipient, string? templateKey, Language language, string? subject, string body, string? correlationId, DateTime utcNow)
        : base(Guid.NewGuid())
    {
        UserId = userId;
        Channel = channel;
        Recipient = recipient;
        TemplateKey = templateKey;
        Language = language;
        Subject = subject;
        Body = body;
        CorrelationId = correlationId;
        Status = MessageStatus.Queued;
        CreatedAt = utcNow;
    }

    public Guid? UserId { get; private set; }

    public NotificationChannel Channel { get; private set; }

    /// <summary>Phone number, device token or e-mail address.</summary>
    public string Recipient { get; private set; } = string.Empty;

    public string? TemplateKey { get; private set; }

    public Language Language { get; private set; }

    public string? Subject { get; private set; }

    public string Body { get; private set; } = string.Empty;

    /// <summary>The booking reference or other id that caused the message.</summary>
    public string? CorrelationId { get; private set; }

    public Guid? CampaignId { get; private set; }

    public MessageStatus Status { get; private set; }

    public string? ProviderMessageId { get; private set; }

    public string? Error { get; private set; }

    public int Attempts { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime? SentAt { get; private set; }

    public void ForCampaign(Guid campaignId) => CampaignId = campaignId;

    public void MarkSent(string? providerMessageId, DateTime utcNow)
    {
        Attempts++;
        Status = MessageStatus.Sent;
        ProviderMessageId = providerMessageId;
        SentAt = utcNow;
        Error = null;
    }

    public void MarkDelivered() => Status = MessageStatus.Delivered;

    public void MarkFailed(string error)
    {
        Attempts++;
        Status = MessageStatus.Failed;
        Error = error.Length > 1000 ? error[..1000] : error;
    }
}

/// <summary>An Expo push token of one installed app. A token belongs to one user at a time.</summary>
public sealed class DeviceToken : Entity
{
    private DeviceToken()
    {
    }

    public DeviceToken(Guid userId, string token, DevicePlatform platform, string appName, Language language, DateTime utcNow)
        : base(Guid.NewGuid())
    {
        Token = token;
        CreatedAt = utcNow;
        Refresh(userId, platform, appName, language, utcNow);
    }

    public Guid UserId { get; private set; }

    public string Token { get; private set; } = string.Empty;

    public DevicePlatform Platform { get; private set; }

    /// <summary>"customer" or "driver".</summary>
    public string AppName { get; private set; } = string.Empty;

    public Language Language { get; private set; }

    public bool IsActive { get; private set; }

    public DateTime CreatedAt { get; private set; }

    public DateTime LastSeenAt { get; private set; }

    public void Refresh(Guid userId, DevicePlatform platform, string appName, Language language, DateTime utcNow)
    {
        UserId = userId;
        Platform = platform;
        AppName = appName;
        Language = language;
        IsActive = true;
        LastSeenAt = utcNow;
    }

    public void Deactivate() => IsActive = false;
}

/// <summary>A marketing or service push/SMS sent by an admin to a group of users.</summary>
public sealed class Campaign : AuditableEntity
{
    private Campaign()
    {
    }

    public Campaign(string name, NotificationChannel channel, CampaignAudience audience, Guid? routeId, LocalizedText title, LocalizedText body, DateTime? scheduledAtUtc)
        : base(Guid.NewGuid())
    {
        if (audience == CampaignAudience.CustomersOfRoute && routeId is null)
        {
            throw new DomainException("campaign.route", "Choose a route for this audience.");
        }

        Name = name;
        Channel = channel;
        Audience = audience;
        RouteId = audience == CampaignAudience.CustomersOfRoute ? routeId : null;
        TitleEn = title.En;
        TitleTa = title.Ta;
        TitleSi = title.Si;
        BodyEn = body.En;
        BodyTa = body.Ta;
        BodySi = body.Si;
        ScheduledAt = scheduledAtUtc;
        Status = scheduledAtUtc is null ? CampaignStatus.Draft : CampaignStatus.Scheduled;
    }

    public string Name { get; private set; } = string.Empty;

    public NotificationChannel Channel { get; private set; }

    public CampaignAudience Audience { get; private set; }

    public Guid? RouteId { get; private set; }

    public string TitleEn { get; private set; } = string.Empty;

    public string TitleTa { get; private set; } = string.Empty;

    public string TitleSi { get; private set; } = string.Empty;

    public string BodyEn { get; private set; } = string.Empty;

    public string BodyTa { get; private set; } = string.Empty;

    public string BodySi { get; private set; } = string.Empty;

    public DateTime? ScheduledAt { get; private set; }

    public CampaignStatus Status { get; private set; }

    public int RecipientCount { get; private set; }

    public int SentCount { get; private set; }

    public int FailedCount { get; private set; }

    public DateTime? CompletedAt { get; private set; }

    public (string Title, string Body) TextFor(Language language) => language switch
    {
        Language.Tamil => (TitleTa, BodyTa),
        Language.Sinhala => (TitleSi, BodySi),
        _ => (TitleEn, BodyEn),
    };

    /// <summary>Changes a draft or scheduled campaign's audience and text.</summary>
    public void Update(string name, CampaignAudience audience, Guid? routeId, LocalizedText title, LocalizedText body)
    {
        EnsureEditable();
        if (audience == CampaignAudience.CustomersOfRoute && routeId is null)
        {
            throw new DomainException("campaign.route", "Choose a route for this audience.");
        }

        Name = name;
        Audience = audience;
        RouteId = audience == CampaignAudience.CustomersOfRoute ? routeId : null;
        TitleEn = title.En;
        TitleTa = title.Ta;
        TitleSi = title.Si;
        BodyEn = body.En;
        BodyTa = body.Ta;
        BodySi = body.Si;
    }

    /// <summary>A scheduled campaign goes back to draft (it will not be sent).</summary>
    public void Unschedule()
    {
        EnsureEditable();
        ScheduledAt = null;
        Status = CampaignStatus.Draft;
    }

    public bool IsDue(DateTime utcNow) => Status == CampaignStatus.Scheduled && ScheduledAt <= utcNow;

    /// <summary>Nobody was in the audience: the campaign ends at once.</summary>
    public void CompleteEmpty(DateTime utcNow)
    {
        RecipientCount = 0;
        Status = CampaignStatus.Sent;
        CompletedAt = utcNow;
    }

    public void Schedule(DateTime scheduledAtUtc)
    {
        EnsureEditable();
        ScheduledAt = scheduledAtUtc;
        Status = CampaignStatus.Scheduled;
    }

    public void StartSending(int recipientCount)
    {
        if (Status is not (CampaignStatus.Draft or CampaignStatus.Scheduled))
        {
            throw new DomainException("campaign.state", "This campaign has already been sent or cancelled.");
        }

        RecipientCount = recipientCount;
        Status = CampaignStatus.Sending;
    }

    public void RecordResult(int sent, int failed, DateTime utcNow)
    {
        SentCount += sent;
        FailedCount += failed;
        if (SentCount + FailedCount >= RecipientCount)
        {
            Status = CampaignStatus.Sent;
            CompletedAt = utcNow;
        }
    }

    public void Cancel()
    {
        EnsureEditable();
        Status = CampaignStatus.Cancelled;
    }

    private void EnsureEditable()
    {
        if (Status is not (CampaignStatus.Draft or CampaignStatus.Scheduled))
        {
            throw new DomainException("campaign.state", "Only a draft or scheduled campaign can be changed.");
        }
    }
}

public sealed record LocalizedText(string En, string Ta, string Si);
