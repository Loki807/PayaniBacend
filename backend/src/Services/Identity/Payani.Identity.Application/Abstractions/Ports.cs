using Payani.Identity.Domain.Users;

namespace Payani.Identity.Application.Abstractions;

/// <summary>Delivers an OTP code by SMS. Development logs the code; Phase 7 sends it through the SMS gateway.</summary>
public interface IOtpSender
{
    Task SendAsync(string phoneNumber, string code, string languageCode, CancellationToken cancellationToken);
}

/// <summary>Per-phone OTP limits (cooldown between sends and a cap per hour), backed by Redis.</summary>
public interface IOtpThrottle
{
    Task<OtpThrottleResult> TryAcquireAsync(string phoneNumber, CancellationToken cancellationToken);
}

public sealed record OtpThrottleResult(bool Allowed, TimeSpan RetryAfter, string? Reason)
{
    public static readonly OtpThrottleResult Ok = new(true, TimeSpan.Zero, null);

    public static OtpThrottleResult Denied(TimeSpan retryAfter, string reason) => new(false, retryAfter, reason);
}

/// <summary>Publishes integration events through the transactional outbox (sent when SaveChanges commits).</summary>
public interface IIntegrationEventPublisher
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken)
        where TEvent : class;
}

/// <summary>Creates tokens for a user. Implemented with the shared JWT issuer.</summary>
public interface ITokenFactory
{
    TimeSpan RefreshTokenLifetime { get; }

    (string Token, DateTime ExpiresAtUtc) CreateAccessToken(User user);

    string CreateRefreshToken();
}

/// <summary>Information about the calling client, for logs and token records.</summary>
public interface IClientContext
{
    string? IpAddress { get; }

    string? UserAgent { get; }
}
