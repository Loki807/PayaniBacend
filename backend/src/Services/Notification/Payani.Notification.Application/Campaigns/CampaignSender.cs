using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Campaigns;

/// <summary>
/// Sends campaigns whose time has come (run every minute by a job). Messages go out in batches and every one is
/// logged with the campaign id, so the admin panel shows progress and failures.
/// </summary>
public sealed partial class CampaignSender(
    INotificationDbContext db,
    CampaignAudienceQuery audience,
    ISmsSender sms,
    IPushSender push,
    TimeProvider time,
    ILogger<CampaignSender> logger)
{
    private const int BatchSize = 100;

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task SendDueAsync(CancellationToken cancellationToken)
    {
        var now = UtcNow;
        var due = await db.Campaigns
            .Where(campaign => campaign.Status == CampaignStatus.Scheduled && campaign.ScheduledAt <= now)
            .OrderBy(campaign => campaign.ScheduledAt)
            .Select(campaign => campaign.Id)
            .ToListAsync(cancellationToken);
        foreach (var campaignId in due)
        {
            await SendAsync(campaignId, cancellationToken);
        }
    }

    public async Task SendAsync(Guid campaignId, CancellationToken cancellationToken)
    {
        var campaign = await db.Campaigns.FirstOrDefaultAsync(item => item.Id == campaignId, cancellationToken);
        if (campaign is null || !campaign.IsDue(UtcNow))
        {
            return;
        }

        if (campaign.Channel == NotificationChannel.Push)
        {
            await SendPushAsync(campaign, cancellationToken);
        }
        else
        {
            await SendSmsAsync(campaign, cancellationToken);
        }

        LogSent(campaign.Name, campaign.SentCount, campaign.FailedCount);
    }

    private async Task SendSmsAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        var recipients = await audience.SmsRecipientsAsync(campaign.Audience, campaign.RouteId, cancellationToken);
        if (!await StartAsync(campaign, recipients.Count, cancellationToken))
        {
            return;
        }

        foreach (var batch in recipients.Chunk(BatchSize))
        {
            int sent = 0, failed = 0;
            foreach (var recipient in batch)
            {
                var (_, body, language) = TextFor(campaign, recipient.Language);
                var log = NewLog(campaign, recipient.UserId, NotificationChannel.Sms, recipient.PhoneNumber, language, null, body);
                var result = await sms.SendAsync(recipient.PhoneNumber, body, cancellationToken);
                if (Record(log, result))
                {
                    sent++;
                }
                else
                {
                    failed++;
                }
            }

            campaign.RecordResult(sent, failed, UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task SendPushAsync(Campaign campaign, CancellationToken cancellationToken)
    {
        var devices = await audience.PushRecipientsAsync(campaign.Audience, campaign.RouteId, cancellationToken);
        if (!await StartAsync(campaign, devices.Count, cancellationToken))
        {
            return;
        }

        var data = new Dictionary<string, string> { ["type"] = "campaign", ["campaignId"] = campaign.Id.ToString() };
        foreach (var batch in devices.Chunk(BatchSize))
        {
            var outgoing = batch.Select(device =>
            {
                var (title, body, language) = TextFor(campaign, device.Language);
                var log = NewLog(campaign, device.UserId, NotificationChannel.Push, device.Token, language, title, body);
                return (Device: device, Log: log, Message: new PushMessage(device.Token, title, body, data));
            }).ToList();

            var results = await push.SendAsync(outgoing.Select(item => item.Message).ToList(), cancellationToken);
            int sent = 0, failed = 0;
            for (var index = 0; index < outgoing.Count; index++)
            {
                var result = index < results.Count ? results[index] : DeliveryResult.Failed("The push service returned no result for this message.");
                if (Record(outgoing[index].Log, result))
                {
                    sent++;
                }
                else
                {
                    failed++;
                    if (result.RecipientGone)
                    {
                        outgoing[index].Device.Deactivate();
                    }
                }
            }

            campaign.RecordResult(sent, failed, UtcNow);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>Marks the campaign as sending before anything goes out, so a second run never sends it twice.</summary>
    private async Task<bool> StartAsync(Campaign campaign, int recipientCount, CancellationToken cancellationToken)
    {
        if (recipientCount == 0)
        {
            campaign.CompleteEmpty(UtcNow);
            await db.SaveChangesAsync(cancellationToken);
            return false;
        }

        campaign.StartSending(recipientCount);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private NotificationMessage NewLog(Campaign campaign, Guid? userId, NotificationChannel channel, string recipient, Language language, string? subject, string body)
    {
        var log = new NotificationMessage(userId, channel, recipient, null, language, subject, body, $"campaign:{campaign.Id:N}", UtcNow);
        log.ForCampaign(campaign.Id);
        db.Messages.Add(log);
        return log;
    }

    private bool Record(NotificationMessage log, DeliveryResult result)
    {
        if (result.Succeeded)
        {
            log.MarkSent(result.ProviderMessageId, UtcNow);
            return true;
        }

        log.MarkFailed(result.Error ?? "Not sent.");
        return false;
    }

    /// <summary>The text in the person's language, or English when that translation was left empty.</summary>
    private static (string Title, string Body, Language Language) TextFor(Campaign campaign, Language language)
    {
        var (title, body) = campaign.TextFor(language);
        if (!string.IsNullOrWhiteSpace(body))
        {
            return (string.IsNullOrWhiteSpace(title) ? "Payani" : title, body, language);
        }

        var (titleEn, bodyEn) = campaign.TextFor(Language.English);
        return (string.IsNullOrWhiteSpace(titleEn) ? "Payani" : titleEn, bodyEn, Language.English);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Campaign {Name} sent: {Sent} delivered to the provider, {Failed} failed")]
    private partial void LogSent(string name, int sent, int failed);
}
