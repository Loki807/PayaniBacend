using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Payani.BuildingBlocks.Application.Abstractions;
using Payani.ServiceDefaults.Http;
using Payani.ServiceDefaults.Observability;
using Payani.ServiceDefaults.Security;

namespace Payani.ServiceDefaults;

/// <summary>
/// Cross-cutting defaults shared by the gateway and every service: logging, tracing, health checks,
/// service discovery, resilient HTTP clients, problem details and the current user.
/// </summary>
public static class Extensions
{
    public const string LiveTag = "live";
    public const string ReadyTag = "ready";

    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder, string serviceName)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(serviceName);

        builder.AddPayaniLogging(serviceName);
        builder.AddPayaniOpenTelemetry(serviceName);

        builder.Services.AddHealthChecks()
            .AddCheck("self", () => HealthCheckResult.Healthy(), [LiveTag]);

        builder.Services.AddServiceDiscovery();
        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // Polly-based retry, timeout and circuit breaker for every outgoing HTTP call.
            http.AddStandardResilienceHandler();
            http.AddServiceDiscovery();
        });

        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddHttpContextAccessor();
        builder.Services.TryAddScoped<ICurrentUser, HttpCurrentUser>();

        builder.Services.AddProblemDetails(options =>
            options.CustomizeProblemDetails = context =>
            {
                context.ProblemDetails.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
                context.ProblemDetails.Extensions["service"] = serviceName;
            });
        builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

        return builder;
    }

    /// <summary>
    /// Maps /health/live (process is up) and /health/ready (dependencies such as SQL Server and Redis are reachable),
    /// plus /health with a JSON report of every check.
    /// </summary>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains(LiveTag),
        }).AllowAnonymous();

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => !registration.Tags.Contains(LiveTag) || registration.Tags.Contains(ReadyTag),
        }).AllowAnonymous();

        app.MapHealthChecks("/health", new HealthCheckOptions
        {
            ResponseWriter = HealthReportWriter.WriteAsync,
        }).AllowAnonymous();

        return app;
    }

    /// <summary>
    /// Request logging, exception handler, and status code pages as problem details. Request logging comes first so
    /// it records the status the client actually got (for example 422 for a business rule, not 500).
    /// </summary>
    public static WebApplication UsePayaniDefaults(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UsePayaniRequestLogging();
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        return app;
    }
}
