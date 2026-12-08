using System.Diagnostics;
using Serilog.Context;

namespace Payani.ApiGateway.Middleware;

/// <summary>
/// Makes sure every request has an X-Correlation-Id header. It is passed on to the services (YARP forwards request
/// headers), returned to the client, and added to every log line, so one request can be followed across services.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var incoming = context.Request.Headers[HeaderName].ToString();
        var correlationId = IsValid(incoming) ? incoming : Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");

        context.Request.Headers[HeaderName] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    private static bool IsValid(string value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= MaxLength && value.All(c => char.IsLetterOrDigit(c) || c is '-' or '_');
}
