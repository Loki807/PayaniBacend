using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.BuildingBlocks.Domain;
using Payani.Payment.Application.Payouts;
using Payani.Payment.Application.Refunds;

namespace Payani.Payment.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class PaymentJobOptions : JobOptions
{
    /// <summary>How often queued refunds are sent to PayHere (default every minute).</summary>
    public string ProcessRefundsCron { get; set; } = "* * * * *";

    /// <summary>When last week's draft payouts are made (default Monday 03:00 Sri Lanka time).</summary>
    public string WeeklyPayoutsCron { get; set; } = "0 3 * * 1";
}

/// <summary>Hangfire entry point for the weekly settlement.</summary>
public sealed class WeeklyPayoutJob(PayoutService payouts)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var result = await payouts.GenerateAsync(null, cancellationToken);
        if (result.IsFailure)
        {
            throw new InvalidOperationException($"Weekly payouts were not made: {result.Error.Message}");
        }
    }
}

public static class PaymentJobs
{
    public const string ProcessRefundsJobId = "process-refunds";
    public const string WeeklyPayoutsJobId = "weekly-payouts";

    public static WebApplication UsePaymentJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<PaymentJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
        jobs.AddOrUpdate<RefundProcessor>(
            ProcessRefundsJobId,
            processor => processor.ProcessQueuedAsync(CancellationToken.None),
            options.ProcessRefundsCron);
        jobs.AddOrUpdate<WeeklyPayoutJob>(
            WeeklyPayoutsJobId,
            job => job.RunAsync(CancellationToken.None),
            options.WeeklyPayoutsCron,
            new RecurringJobOptions { TimeZone = SriLankaTime.TimeZone });

        return app.UsePayaniHangfireDashboard(options);
    }
}
