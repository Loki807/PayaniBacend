using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Caching;
using Payani.Identity.Application.Abstractions;
using Payani.Identity.Application.Auth;
using StackExchange.Redis;

namespace Payani.Identity.Infrastructure.Otp;

/// <summary>
/// Two Redis counters per phone: a cooldown key (one send per ResendCooldownSeconds) and an hourly counter
/// (MaxSendsPerHour). Works across all Identity instances.
/// </summary>
public sealed class RedisOtpThrottle(IConnectionMultiplexer redis, IOptions<OtpOptions> options) : IOtpThrottle
{
    public async Task<OtpThrottleResult> TryAcquireAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        var otp = options.Value;
        var database = redis.GetDatabase();
        var baseKey = RedisKeys.OtpAttempts(phoneNumber);

        if (otp.ResendCooldownSeconds > 0)
        {
            var cooldownKey = $"{baseKey}:cooldown";
            var acquired = await database.StringSetAsync(cooldownKey, "1", TimeSpan.FromSeconds(otp.ResendCooldownSeconds), When.NotExists);
            if (!acquired)
            {
                var ttl = await database.KeyTimeToLiveAsync(cooldownKey) ?? TimeSpan.FromSeconds(otp.ResendCooldownSeconds);
                return OtpThrottleResult.Denied(ttl, $"Please wait {Math.Ceiling(ttl.TotalSeconds)} seconds before asking for another code.");
            }
        }

        var hourKey = $"{baseKey}:hour";
        var count = await database.StringIncrementAsync(hourKey);
        if (count == 1)
        {
            await database.KeyExpireAsync(hourKey, TimeSpan.FromHours(1));
        }

        if (count > otp.MaxSendsPerHour)
        {
            var ttl = await database.KeyTimeToLiveAsync(hourKey) ?? TimeSpan.FromHours(1);
            return OtpThrottleResult.Denied(ttl, "Too many codes were sent to this number. Please try again later.");
        }

        return OtpThrottleResult.Ok;
    }
}
