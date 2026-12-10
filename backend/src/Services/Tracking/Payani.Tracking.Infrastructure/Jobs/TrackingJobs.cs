using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.Tracking.Application;

namespace Payani.Tracking.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class TrackingJobOptions : JobOptions
{
    /// <summary>When GPS history older than 30 days is deleted (default 03:30 Sri Lanka time).</summary>
    public string PurgeHistoryCron { get; set; } = "30 3 * * *";
}

public static class TrackingJobs
{
    public const string PurgeHistoryJobId = "purge-gps-history";

    public static WebApplication UseTrackingJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<TrackingJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<TrackingService>(
            PurgeHistoryJobId,
            tracking => tracking.PurgeHistoryAsync(CancellationToken.None),
            options.PurgeHistoryCron,
            new RecurringJobOptions { TimeZone = Payani.BuildingBlocks.Domain.SriLankaTime.TimeZone });

        return app.UsePayaniHangfireDashboard(options);
    }
}
