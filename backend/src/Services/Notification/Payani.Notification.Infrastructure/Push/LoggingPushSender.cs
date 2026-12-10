using Microsoft.Extensions.Logging;
using Payani.Notification.Application;

namespace Payani.Notification.Infrastructure.Push;

/// <summary>Writes pushes to the log instead of sending them (Push:Provider=Log), for offline development.</summary>
public sealed partial class LoggingPushSender(ILogger<LoggingPushSender> logger) : IPushSender
{
    public Task<IReadOnlyList<DeliveryResult>> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(messages);
        foreach (var message in messages)
        {
            LogPush(message.Token, message.Title, message.Body);
        }

        return Task.FromResult<IReadOnlyList<DeliveryResult>>(messages.Select(_ => DeliveryResult.Sent("dev-log")).ToList());
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "DEV PUSH to {Token}: {Title} | {Body}")]
    private partial void LogPush(string token, string title, string body);
}
