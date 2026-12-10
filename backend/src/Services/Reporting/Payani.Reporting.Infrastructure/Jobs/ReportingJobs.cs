using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Domain;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.Reporting.Application.Reports;

namespace Payani.Reporting.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class ReportingJobOptions : JobOptions
{
    /// <summary>When the last 7 days of totals are rebuilt from the facts (default 02:15 Sri Lanka time).</summary>
    public string RebuildDailyCron { get; set; } = "15 2 * * *";
}

public static class ReportingJobs
{
    public const string RebuildDailyJobId = "rebuild-daily-sales";

    public static WebApplication UseReportingJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<ReportingJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<DailySalesBuilder>(
            RebuildDailyJobId,
            builder => builder.RebuildRecentAsync(CancellationToken.None),
            options.RebuildDailyCron,
            new RecurringJobOptions { TimeZone = SriLankaTime.TimeZone });

        return app.UsePayaniHangfireDashboard(options);
    }
}
