using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.Notification.Domain;

namespace Payani.Notification.Application.Delivery;

/// <summary>An SMS to send from a template. <see cref="LogValues"/> replaces secret values (login codes) in the log.</summary>
public sealed record SmsRequest(
    Guid? UserId,
    string PhoneNumber,
    string TemplateKey,
    Language Language,
    IReadOnlyDictionary<string, string> Values,
    string? CorrelationId,
    IReadOnlyDictionary<string, string>? LogValues = null);

/// <summary>A push to every active device of one user in one app ("customer" or "driver").</summary>
public sealed record PushRequest(
    Guid UserId,
    string AppName,
    string TemplateKey,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyDictionary<string, string> Data,
    string? CorrelationId);

/// <summary>An e-mail to send from a template.</summary>
public sealed record EmailRequest(
    Guid? UserId,
    string Address,
    string? Name,
    string TemplateKey,
    Language Language,
    IReadOnlyDictionary<string, string> Values,
    string? CorrelationId);

/// <summary>
/// Renders templates (in the recipient's language, falling back to English), hands messages to the providers and
/// records every attempt in the message log. Callers save the changes.
/// </summary>
public sealed partial class NotificationDispatcher(
    INotificationDbContext db,
    ISmsSender sms,
    IPushSender push,
    IEmailSender email,
    TimeProvider time,
    ILogger<NotificationDispatcher> logger)
{
    public const string CustomerApp = "customer";
    public const string DriverApp = "driver";

    private DateTime UtcNow => time.GetUtcNow().UtcDateTime;

    public async Task SendSmsAsync(SmsRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var template = await FindTemplateAsync(request.TemplateKey, NotificationChannel.Sms, request.Language, cancellationToken);
        if (template is null)
        {
            return;
        }

        var text = NotificationTemplate.Render(template.Body, request.Values);
        var logged = request.LogValues is null ? text : NotificationTemplate.Render(template.Body, request.LogValues);
        var message = new NotificationMessage(request.UserId, NotificationChannel.Sms, request.PhoneNumber, request.TemplateKey, template.Language, null, logged, request.CorrelationId, UtcNow);
        db.Messages.Add(message);
        Record(message, await sms.SendAsync(request.PhoneNumber, text, cancellationToken));
    }

    public async Task SendPushAsync(PushRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var devices = await db.DeviceTokens
            .Where(device => device.UserId == request.UserId && device.IsActive && device.AppName == request.AppName)
            .ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        var outgoing = new List<(DeviceToken Device, NotificationMessage Log, PushMessage Push)>();
        foreach (var languageGroup in devices.GroupBy(device => device.Language))
        {
            var template = await FindTemplateAsync(request.TemplateKey, NotificationChannel.Push, languageGroup.Key, cancellationToken);
            if (template is null)
            {
                continue;
            }

            var title = NotificationTemplate.Render(template.Subject ?? "Payani", request.Values);
            var body = NotificationTemplate.Render(template.Body, request.Values);
            foreach (var device in languageGroup)
            {
                var log = new NotificationMessage(request.UserId, NotificationChannel.Push, device.Token, request.TemplateKey, template.Language, title, body, request.CorrelationId, UtcNow);
                db.Messages.Add(log);
                outgoing.Add((device, log, new PushMessage(device.Token, title, body, request.Data)));
            }
        }

        if (outgoing.Count == 0)
        {
            return;
        }

        var results = await push.SendAsync(outgoing.Select(item => item.Push).ToList(), cancellationToken);
        for (var index = 0; index < outgoing.Count; index++)
        {
            var result = index < results.Count ? results[index] : DeliveryResult.Failed("The push service returned no result for this message.");
            Record(outgoing[index].Log, result);
            if (result.RecipientGone)
            {
                outgoing[index].Device.Deactivate();
            }
        }
    }

    public async Task SendEmailAsync(EmailRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!MailAddress.TryCreate(request.Address, out _))
        {
            LogBadAddress(request.TemplateKey, request.CorrelationId);
            return;
        }

        var template = await FindTemplateAsync(request.TemplateKey, NotificationChannel.Email, request.Language, cancellationToken);
        if (template is null)
        {
            return;
        }

        var subject = NotificationTemplate.Render(template.Subject ?? "Payani", request.Values);
        var body = NotificationTemplate.Render(template.Body, request.Values);
        var message = new NotificationMessage(request.UserId, NotificationChannel.Email, request.Address, request.TemplateKey, template.Language, subject, body, request.CorrelationId, UtcNow);
        db.Messages.Add(message);
        Record(message, await email.SendAsync(new EmailMessage(request.Address, request.Name, subject, body), cancellationToken));
    }

    /// <summary>Sends a logged SMS or e-mail again with its stored text. Login codes are stored masked and are never re-sent.</summary>
    public async Task<bool> ResendAsync(NotificationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (!CanResend(message))
        {
            return false;
        }

        var result = message.Channel == NotificationChannel.Sms
            ? await sms.SendAsync(message.Recipient, message.Body, cancellationToken)
            : await email.SendAsync(new EmailMessage(message.Recipient, null, message.Subject ?? "Payani", message.Body), cancellationToken);
        Record(message, result);
        return result.Succeeded;
    }

    /// <summary>Sends free text (an admin's test message) and logs it.</summary>
    public async Task<NotificationMessage> SendTextAsync(NotificationChannel channel, string recipient, string? subject, string text, CancellationToken cancellationToken)
    {
        var message = new NotificationMessage(null, channel, recipient, null, Language.English, subject, text, "admin-test", UtcNow);
        db.Messages.Add(message);
        var result = channel == NotificationChannel.Email
            ? await email.SendAsync(new EmailMessage(recipient, null, subject ?? "Payani test", text), cancellationToken)
            : await sms.SendAsync(recipient, text, cancellationToken);
        Record(message, result);
        return message;
    }

    public static bool CanResend(NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return message.Status == MessageStatus.Failed
            && message.Channel is NotificationChannel.Sms or NotificationChannel.Email
            && message.TemplateKey != TemplateKeys.OtpLogin;
    }

    /// <summary>The active template in <paramref name="language"/>, or the English one when that language has none.</summary>
    private async Task<NotificationTemplate?> FindTemplateAsync(string key, NotificationChannel channel, Language language, CancellationToken cancellationToken)
    {
        var candidates = await db.Templates.AsNoTracking()
            .Where(template => template.Key == key && template.Channel == channel && template.IsActive
                && (template.Language == language || template.Language == Language.English))
            .ToListAsync(cancellationToken);
        var template = candidates.FirstOrDefault(candidate => candidate.Language == language) ?? candidates.FirstOrDefault();
        if (template is null)
        {
            LogNoTemplate(key, channel);
        }

        return template;
    }

    private void Record(NotificationMessage message, DeliveryResult result)
    {
        if (result.Succeeded)
        {
            message.MarkSent(result.ProviderMessageId, UtcNow);
            return;
        }

        message.MarkFailed(result.Error ?? "Unknown provider error.");
        LogFailed(message.Channel, message.TemplateKey, message.CorrelationId, result.Error);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "No active {Channel} template {Key}; nothing was sent")]
    private partial void LogNoTemplate(string key, NotificationChannel channel);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Channel} message {Key} for {CorrelationId} failed: {Error}")]
    private partial void LogFailed(NotificationChannel channel, string? key, string? correlationId, string? error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "E-mail {Key} for {CorrelationId} skipped: the address is not valid")]
    private partial void LogBadAddress(string key, string? correlationId);
}
