using Microsoft.Extensions.Logging;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Email;

/// <summary>Writes e-mails to the log instead of sending them (Email:Provider=Log), for development.</summary>
public sealed partial class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task<DeliveryResult> SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        LogEmail(message.To, message.Subject, message.TextBody);
        return Task.FromResult(DeliveryResult.Sent("dev-log"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "DEV EMAIL to {To}: {Subject}\n{Body}")]
    private partial void LogEmail(string to, string subject, string body);
}
