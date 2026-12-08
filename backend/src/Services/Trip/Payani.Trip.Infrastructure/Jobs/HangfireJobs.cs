using Hangfire;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Payani.BuildingBlocks.Domain;
using Payani.Trip.Application.Scheduling;

namespace Payani.Trip.Infrastructure.Jobs;

public static class HangfireJobs
{
    public const string GenerateTripsJobId = "generate-trips";

    /// <summary>Registers the nightly trip generation and, in Development when enabled, the dashboard.</summary>
    public static WebApplication UseTripJobs(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        var options = app.Services.GetRequiredService<IOptions<TripJobOptions>>().Value;
        if (!options.Enabled)
        {
            return app;
        }

        var jobs = app.Services.GetRequiredService<IRecurringJobManager>();
        jobs.AddOrUpdate<TripGenerationService>(
            GenerateTripsJobId,
            service => service.RunNightlyAsync(CancellationToken.None),
            options.GenerateTripsCron,
            new RecurringJobOptions { TimeZone = SriLankaTime.TimeZone });

        if (options.Dashboard && app.Environment.IsDevelopment())
        {
            // Development only: the dashboard's default filter allows local requests only.
            app.UseHangfireDashboard("/hangfire");
        }

        return app;
    }
}
