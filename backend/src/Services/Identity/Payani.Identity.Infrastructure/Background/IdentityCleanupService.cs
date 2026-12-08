using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payani.Identity.Infrastructure.Persistence;

namespace Payani.Identity.Infrastructure.Background;

/// <summary>
/// Every hour, deletes OTP challenges older than a day and refresh tokens that expired or were revoked more than
/// 30 days ago, so the tables stay small.
/// </summary>
public sealed class IdentityCleanupService(IServiceScopeFactory scopes, TimeProvider time, ILogger<IdentityCleanupService> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, time);
        do
        {
            try
            {
                await CleanAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Identity cleanup failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task CleanAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var now = time.GetUtcNow().UtcDateTime;

        var otpCutoff = now.AddDays(-1);
        var otps = await db.OtpChallenges.Where(otp => otp.CreatedAt < otpCutoff).ExecuteDeleteAsync(cancellationToken);

        var tokenCutoff = now.AddDays(-30);
        var tokens = await db.RefreshTokens
            .Where(token => token.ExpiresAt < tokenCutoff || (token.RevokedAt != null && token.RevokedAt < tokenCutoff))
            .ExecuteDeleteAsync(cancellationToken);

        if (otps + tokens > 0)
        {
            logger.LogInformation("Identity cleanup removed {Otps} OTP challenges and {Tokens} refresh tokens", otps, tokens);
        }
    }
}
