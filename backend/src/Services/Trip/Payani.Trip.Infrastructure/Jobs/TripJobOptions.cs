namespace Payani.Trip.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class TripJobOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Runs the Hangfire server in this process. Turn off in tests or when another instance runs jobs.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Cron in Sri Lanka time for generating trips (default 01:30 every night).</summary>
    public string GenerateTripsCron { get; set; } = "30 1 * * *";

    /// <summary>Shows the Hangfire dashboard at /hangfire (Development only, never in production).</summary>
    public bool Dashboard { get; set; }
}
