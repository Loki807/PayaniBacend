using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Domain;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.Notification.Application.Campaigns;
using Payani.Notification.Application.Jobs;

namespace Payani.Notification.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class NotificationJobOptions : JobOptions
{
    /// <summary>How often due trip reminders are looked for (default every 5 minutes).</summary>
    public string RemindersCron { get; set; } = "*/5 * * * *";

    /// <summary>How often failed SMS and e-mail are tried again (default every 10 minutes).</summary>
    public string RetryCron { get; set; } = "*/10 * * * *";

    /// <summary>When old log rows are deleted (default 03:45 Sri Lanka time).</summary>
    public string PurgeCron { get; set; } = "45 3 * * *";

    /// <summary>How often due campaigns are sent (default every minute).</summary>
    public string CampaignsCron { get; set; } = "* * * * *";
}

public static class NotificationJobs
{
    public const string RemindersJobId = "trip-reminders";
    public const string RetryJobId = "retry-failed-messages";
    public const string PurgeJobId = "purge-notification-log";
    public const string CampaignsJobId = "send-campaigns";

    public static WebApplication UseNotificationJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<NotificationJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
        var schedule = new RecurringJobOptions { TimeZone = SriLankaTime.TimeZone };
        jobs.AddOrUpdate<NotificationJobsService>(RemindersJobId, service => service.SendDueRemindersAsync(CancellationToken.None), options.RemindersCron, schedule);
        jobs.AddOrUpdate<NotificationJobsService>(RetryJobId, service => service.RetryFailedAsync(CancellationToken.None), options.RetryCron, schedule);
        jobs.AddOrUpdate<NotificationJobsService>(PurgeJobId, service => service.PurgeAsync(CancellationToken.None), options.PurgeCron, schedule);
        jobs.AddOrUpdate<CampaignSender>(CampaignsJobId, sender => sender.SendDueAsync(CancellationToken.None), options.CampaignsCron, schedule);

        return app.UsePayaniHangfireDashboard(options);
    }
}
