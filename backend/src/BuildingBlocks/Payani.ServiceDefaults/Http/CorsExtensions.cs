using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Payani.ServiceDefaults.Http;

public static class CorsExtensions
{
    public const string PolicyName = "payani-clients";

    /// <summary>
    /// CORS for the Angular website and admin panel. Origins come from Cors:AllowedOrigins
    /// (for example http://localhost:4200 and http://localhost:4300 in development). Mobile apps do not need CORS.
    /// </summary>
    public static IHostApplicationBuilder AddPayaniCors(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

        builder.Services.AddCors(options => options.AddPolicy(PolicyName, policy =>
        {
            if (origins.Length == 0)
            {
                return;
            }

            policy.WithOrigins(origins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                .WithExposedHeaders("Location", "Retry-After", "X-Correlation-Id")
                .SetPreflightMaxAge(TimeSpan.FromMinutes(10));
        }));

        return builder;
    }
}
