using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace Payani.ApiGateway.Middleware;

public static class HubTokenExtensions
{
    /// <summary>
    /// Browsers and the SignalR client cannot send an Authorization header on WebSocket upgrades, so for /hubs paths
    /// the token is read from the access_token query string, as SignalR recommends.
    /// </summary>
    public static IServiceCollection AddGatewayHubTokenSupport(this IServiceCollection services)
    {
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            var previous = options.Events?.OnMessageReceived;
            options.Events ??= new JwtBearerEvents();
            options.Events.OnMessageReceived = async context =>
            {
                if (previous is not null)
                {
                    await previous(context);
                }

                var token = context.Request.Query["access_token"].ToString();
                if (string.IsNullOrEmpty(context.Token)
                    && !string.IsNullOrEmpty(token)
                    && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                {
                    context.Token = token;
                }
            };
        });

        return services;
    }
}
