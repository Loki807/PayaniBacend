using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Payani.Notification.Application.Delivery;
using Payani.Notification.Application.Templates;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Jobs;

/// <summary>Work done on a schedule: trip reminders, retrying failed SMS and e-mail, and trimming old data.</summary>
public sealed partial class NotificationJobsService(
    INotificationDbContext db,
    NotificationDispatcher dispatcher,
    IOptions<NotificationOptions> options,
    TimeProvider time,
    ILogger<NotificationJobsService> logger)
{
    private const int BatchSize = 200;

    private NotificationOptions Options => options.Value;

    /// <summary>Sends the "your trip is soon" push (and SMS) for departures inside the reminder window.</summary>
    public async Task<int> SendDueRemindersAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var lead = TimeSpan.FromMinutes(Options.ReminderLeadMinutes);
        var windowEnd = now + lead;
        var contacts = await db.BookingContacts
            .Where(contact => !contact.IsCancelled && contact.RemindedAt == null && contact.DepartureUtc > now && contact.DepartureUtc <= windowEnd)
            .OrderBy(contact => contact.DepartureUtc)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var contact in contacts)
        {
            if (contact.NeedsReminder(now, lead))
            {
                var values = new Dictionary<string, string>
                {
                    ["reference"] = contact.Reference,
                    ["name"] = contact.ContactName,
                    ["from"] = contact.FromName,
                    ["to"] = contact.ToName,
                    ["date"] = MessageFormat.Date(contact.DepartureUtc),
                    ["time"] = MessageFormat.Time(contact.DepartureUtc),
                    ["pickup"] = contact.FromName,
                    ["seats"] = contact.Seats,
                };
                var data = new Dictionary<string, string> { ["type"] = "booking", ["bookingId"] = contact.Id.ToString() };
                await dispatcher.SendPushAsync(
                    new PushRequest(contact.PayerUserId, NotificationDispatcher.CustomerApp, TemplateKeys.TripReminder, values, data, contact.Reference),
                    cancellationToken);
                if (Options.ReminderSms)
                {
                    await dispatcher.SendSmsAsync(
                        new SmsRequest(contact.PayerUserId, contact.ContactPhone, TemplateKeys.TripReminder, contact.Language, values, contact.Reference),
                        cancellationToken);
                }

                sent++;
            }

            // Booked inside the window: the confirmation was the reminder. Either way this booking is done.
            contact.MarkReminded(now);
            await db.SaveChangesAsync(cancellationToken);
        }

        if (sent > 0)
        {
            LogReminders(sent);
        }

        return sent;
    }

    /// <summary>Tries failed SMS and e-mail again, a few times within a few hours of the first attempt.</summary>
    public async Task<int> RetryFailedAsync(CancellationToken cancellationToken)
    {
        var since = time.GetUtcNow().UtcDateTime.AddHours(-Options.RetryWindowHours);
        var failed = await db.Messages
            .Where(message => message.Status == MessageStatus.Failed
                && (message.Channel == NotificationChannel.Sms || message.Channel == NotificationChannel.Email)
                && message.TemplateKey != TemplateKeys.OtpLogin
                && message.CampaignId == null
                && message.Attempts < Options.MaxAttempts
                && message.CreatedAt >= since)
            .OrderBy(message => message.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var delivered = 0;
        foreach (var message in failed)
        {
            if (await dispatcher.ResendAsync(message, cancellationToken))
            {
                delivered++;
            }

            await db.SaveChangesAsync(cancellationToken);
        }

        return delivered;
    }

    /// <summary>Deletes old log rows and the contacts of trips that left more than 30 days ago.</summary>
    public async Task<int> PurgeAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var messagesBefore = now.AddDays(-Options.KeepMessagesDays);
        var contactsBefore = now.AddDays(-30);
        var messages = await db.Messages.Where(message => message.CreatedAt < messagesBefore).ExecuteDeleteAsync(cancellationToken);
        var contacts = await db.BookingContacts.Where(contact => contact.DepartureUtc < contactsBefore).ExecuteDeleteAsync(cancellationToken);
        return messages + contacts;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sent {Count} trip reminders")]
    private partial void LogReminders(int count);
}
