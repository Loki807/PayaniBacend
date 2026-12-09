using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Infrastructure.Jobs;
using Payani.Payment.Application.Refunds;

namespace Payani.Payment.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class PaymentJobOptions : JobOptions
{
    /// <summary>How often queued refunds are sent to PayHere (default every minute).</summary>
    public string ProcessRefundsCron { get; set; } = "* * * * *";
}

public static class PaymentJobs
{
    public const string ProcessRefundsJobId = "process-refunds";

    public static WebApplication UsePaymentJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<PaymentJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        app.Services.GetRequiredService<IRecurringJobManager>().AddOrUpdate<RefundProcessor>(
            ProcessRefundsJobId,
            processor => processor.ProcessQueuedAsync(CancellationToken.None),
            options.ProcessRefundsCron);

        return app.UsePayaniHangfireDashboard(options);
    }
}
