using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Sms;

/// <summary>
/// Development SMS: writes the text to the log (console, Seq: search "DEV SMS") instead of sending it. Refuses to run
/// outside Development and Testing, so login codes are never logged in production.
/// </summary>
public sealed partial class LoggingSmsSender(IHostEnvironment environment, ILogger<LoggingSmsSender> logger) : ISmsSender
{
    public Task<DeliveryResult> SendAsync(string phoneNumber, string text, CancellationToken cancellationToken)
    {
        if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
        {
            throw new InvalidOperationException("Sms:Provider=Log only runs in Development. Configure Text.lk.");
        }

        LogSms(phoneNumber, text);
        return Task.FromResult(DeliveryResult.Sent("dev-log"));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "DEV SMS to {Phone}: {Text}")]
    private partial void LogSms(string phone, string text);
}
