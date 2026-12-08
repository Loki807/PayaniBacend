using System.Reflection;
using Payani.ApiGateway.RateLimiting;
using Payani.BuildingBlocks.Contracts.Security;
using Yarp.ReverseProxy.Configuration;

namespace Payani.ApiGateway;

/// <summary>The gateway's own small endpoints: version info and a token check.</summary>
public static class GatewayInfo
{
    public const string ServiceName = "payani-gateway";

    public static WebApplication MapGatewayEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var gateway = app.MapGroup("/gateway").WithTags("Gateway");

        gateway.MapGet("/info", (IProxyConfigProvider proxyConfig, IHostEnvironment environment) =>
        {
            var config = proxyConfig.GetConfig();
            return Results.Ok(new
            {
                service = ServiceName,
                version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(),
                environment = environment.EnvironmentName,
                timeZone = "Asia/Colombo",
                routes = config.Routes
                    .OrderBy(route => route.Order ?? 0)
                    .Select(route => new
                    {
                        id = route.RouteId,
                        path = route.Match.Path,
                        cluster = route.ClusterId,
                        authorization = route.AuthorizationPolicy ?? "anonymous",
                        rateLimit = route.RateLimiterPolicy ?? GatewayRateLimitingDefaults.GlobalPolicyLabel,
                    }),
            });
        }).AllowAnonymous();

        // Lets clients and testers confirm a token is accepted before Identity Service exists.
        gateway.MapGet("/me", (HttpContext context) => Results.Ok(new
        {
            userId = context.User.FindFirst(PayaniClaimTypes.Subject)?.Value,
            phoneNumber = context.User.FindFirst(PayaniClaimTypes.PhoneNumber)?.Value,
            roles = context.User.FindAll(PayaniClaimTypes.Role).Select(claim => claim.Value),
            ownerId = context.User.FindFirst(PayaniClaimTypes.OwnerId)?.Value,
            language = context.User.FindFirst(PayaniClaimTypes.Language)?.Value,
        })).RequireAuthorization(PayaniPolicies.Authenticated);

        return app;
    }
}
