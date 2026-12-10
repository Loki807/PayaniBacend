using System.ComponentModel.DataAnnotations;

namespace Payani.Notification.Application;

/// <summary>Notification settings (section "Notifications").</summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    /// <summary>The customer website, used for ticket links in SMS and e-mail, for example https://payani.lk.</summary>
    [Required]
    [Url]
    public string WebBaseUrl { get; set; } = "http://localhost:4200";

    /// <summary>How long before departure the trip reminder goes out.</summary>
    [Range(15, 24 * 60)]
    public int ReminderLeadMinutes { get; set; } = 120;

    /// <summary>Also send the reminder by SMS to the passenger, who may not have the app (diaspora bookings).</summary>
    public bool ReminderSms { get; set; } = true;

    /// <summary>A failed SMS or e-mail is tried again until it has had this many attempts.</summary>
    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    /// <summary>Failed messages older than this are not retried any more.</summary>
    [Range(1, 72)]
    public int RetryWindowHours { get; set; } = 6;

    /// <summary>Sent-message log rows are deleted after this many days.</summary>
    [Range(30, 3650)]
    public int KeepMessagesDays { get; set; } = 365;
}
