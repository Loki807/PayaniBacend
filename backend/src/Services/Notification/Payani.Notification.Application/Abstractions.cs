using Microsoft.EntityFrameworkCore;
using Payani.Notification.Domain;

namespace Payani.Notification.Application;

/// <summary>NotifyDb as the application layer sees it.</summary>
public interface INotificationDbContext
{
    DbSet<NotificationTemplate> Templates { get; }

    DbSet<NotificationMessage> Messages { get; }

    DbSet<DeviceToken> DeviceTokens { get; }

    DbSet<BookingContact> BookingContacts { get; }

    DbSet<Campaign> Campaigns { get; }

    DbSet<AudienceMember> AudienceMembers { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// The outcome of handing one message to a provider. Senders never throw for provider or network failures: they
/// return a failed result, so one broken channel does not stop the others.
/// </summary>
public sealed record DeliveryResult(bool Succeeded, string? ProviderMessageId, string? Error, bool RecipientGone = false)
{
    public static DeliveryResult Sent(string? providerMessageId) => new(true, providerMessageId, null);

    public static DeliveryResult Failed(string error) => new(false, null, error);

    /// <summary>The provider says this push token no longer exists (app removed or token rotated).</summary>
    public static DeliveryResult Gone(string error) => new(false, null, error, RecipientGone: true);
}

/// <summary>Sends one SMS. Text.lk in production; the log in Development.</summary>
public interface ISmsSender
{
    /// <summary>Sends <paramref name="text"/> to <paramref name="phoneNumber"/> (E.164, for example +94771234567).</summary>
    Task<DeliveryResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken);
}

/// <summary>One push notification for one device.</summary>
public sealed record PushMessage(string Token, string Title, string Body, IReadOnlyDictionary<string, string> Data);

/// <summary>Sends push notifications through the Expo push service (which delivers through FCM and APNs).</summary>
public interface IPushSender
{
    /// <summary>Returns one result per message, in the same order.</summary>
    Task<IReadOnlyList<DeliveryResult>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken cancellationToken);
}

/// <summary>One e-mail. <see cref="TextBody"/> is plain text; senders add an HTML version.</summary>
public sealed record EmailMessage(string To, string? ToName, string Subject, string TextBody);

/// <summary>Sends e-mail over SMTP; the log in Development.</summary>
public interface IEmailSender
{
    Task<DeliveryResult> SendAsync(EmailMessage message, CancellationToken cancellationToken);
}
