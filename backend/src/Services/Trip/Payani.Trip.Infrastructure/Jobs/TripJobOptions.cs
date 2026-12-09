using Payani.BuildingBlocks.Infrastructure.Jobs;

namespace Payani.Trip.Infrastructure.Jobs;

/// <summary>Background job settings (section "Jobs").</summary>
public sealed class TripJobOptions : JobOptions
{
    /// <summary>Cron in Sri Lanka time for generating trips (default 01:30 every night).</summary>
    public string GenerateTripsCron { get; set; } = "30 1 * * *";
}
