using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Payani.BuildingBlocks.Contracts.Security;

namespace Payani.ApiGateway.RateLimiting;

/// <summary>Bound from "RateLimiting". Defaults suit a small production deployment.</summary>
public sealed class GatewayRateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    /// <summary>Requests per window for each signed-in user or anonymous IP address.</summary>
    public int GlobalPermitLimit { get; set; } = 120;

    public int GlobalWindowSeconds { get; set; } = 60;

    /// <summary>OTP requests per window per IP address (Identity Service also limits per phone number).</summary>
    public int OtpPermitLimit { get; set; } = 10;

    public int OtpWindowSeconds { get; set; } = 300;

    /// <summary>Payment webhook calls from PayHere per window per IP address.</summary>
    public int WebhookPermitLimit { get; set; } = 60;

    public int WebhookWindowSeconds { get; set; } = 60;
}

public static class GatewayRateLimitingDefaults
{
    /// <summary>Strict policy for OTP send/verify endpoints.</summary>
    public const string OtpPolicy = "otp";

    /// <summary>Policy for payment-provider webhooks.</summary>
    public const string WebhookPolicy = "webhook";

    public const string GlobalPolicyLabel = "global";
}

public static class GatewayRateLimiting
{
    public static IHostApplicationBuilder AddGatewayRateLimiting(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Configuration.GetSection(GatewayRateLimitingOptions.SectionName).Get<GatewayRateLimitingOptions>()
            ?? new GatewayRateLimitingOptions();

        builder.Services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                await Results.Problem(
                    statusCode: StatusCodes.Status429TooManyRequests,
                    title: "Too many requests. Please wait a moment and try again.",
                    type: "https://payani.lk/problems/rate_limited").ExecuteAsync(context.HttpContext);
            };

            limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments("/health")
                    ? RateLimitPartition.GetNoLimiter("health")
                    : RateLimitPartition.GetFixedWindowLimiter(PartitionKey(context), _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.GlobalPermitLimit,
                        Window = TimeSpan.FromSeconds(options.GlobalWindowSeconds),
                        QueueLimit = 0,
                    }));

            limiter.AddPolicy(GatewayRateLimitingDefaults.OtpPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter($"otp:{ClientIp(context)}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.OtpPermitLimit,
                    Window = TimeSpan.FromSeconds(options.OtpWindowSeconds),
                    QueueLimit = 0,
                }));

            limiter.AddPolicy(GatewayRateLimitingDefaults.WebhookPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter($"webhook:{ClientIp(context)}", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = options.WebhookPermitLimit,
                    Window = TimeSpan.FromSeconds(options.WebhookWindowSeconds),
                    QueueLimit = 0,
                }));
        });

        return builder;
    }

    /// <summary>Signed-in users are limited per user id; anonymous callers per IP address.</summary>
    internal static string PartitionKey(HttpContext context)
    {
        var userId = context.User.FindFirst(PayaniClaimTypes.Subject)?.Value;
        return string.IsNullOrEmpty(userId) ? $"ip:{ClientIp(context)}" : $"user:{userId}";
    }

    private static string ClientIp(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
