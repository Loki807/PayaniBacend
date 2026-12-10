using Payani.BuildingBlocks.Application.Abstractions;
using Payani.BuildingBlocks.Contracts.Events;
using Payani.Identity.Application.Abstractions;

namespace Payani.Identity.Infrastructure.Otp;

/// <summary>
/// Sends OTP codes through Notification Service: publishes <see cref="OtpRequested"/> into the outbox, which commits
/// with the challenge. Notification Service sends the SMS with Text.lk (or logs it in Development).
/// </summary>
public sealed class OutboxOtpSender(IIntegrationEventPublisher events) : IOtpSender
{
    public Task SendAsync(string phoneNumber, string code, string languageCode, TimeSpan validFor, CancellationToken cancellationToken) =>
        events.PublishAsync(
            new OtpRequested(phoneNumber, code, languageCode, Math.Max(1, (int)Math.Ceiling(validFor.TotalMinutes))),
            cancellationToken);
}
