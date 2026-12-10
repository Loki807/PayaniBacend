using FluentValidation;
using Payani.Tracking.Domain;

namespace Payani.Tracking.Application;

/// <summary>The live state of a trip: whether it runs and where the vehicle was last seen.</summary>
public sealed record TripLiveState(
    Guid TripId,
    TrackingStatus Status,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    decimal? Latitude,
    decimal? Longitude,
    decimal? SpeedKmh,
    decimal? Heading,
    DateTime? PositionAt);

/// <summary>A new position, as pushed to watchers.</summary>
public sealed record TripPositionMessage(Guid TripId, decimal Latitude, decimal Longitude, decimal? SpeedKmh, decimal? Heading, DateTime RecordedAt);

/// <summary>One GPS fix from the driver app.</summary>
public sealed record PositionFix(decimal Latitude, decimal Longitude, decimal? SpeedKmh, decimal? Heading, decimal? AccuracyMeters, DateTime RecordedAtUtc);

/// <summary>Fixes collected since the last upload (the app sends every few seconds, or a backlog after losing signal).</summary>
public sealed record PositionBatch(IReadOnlyList<PositionFix> Positions);

/// <summary>How many fixes were stored, and the trip's state afterwards.</summary>
public sealed record PositionBatchResult(int Accepted, TripLiveState State);

internal sealed class PositionBatchValidator : AbstractValidator<PositionBatch>
{
    public const int MaxPositions = 200;

    public PositionBatchValidator()
    {
        RuleFor(batch => batch.Positions).NotEmpty();
        RuleFor(batch => batch.Positions.Count).LessThanOrEqualTo(MaxPositions).When(batch => batch.Positions is not null);
        RuleForEach(batch => batch.Positions).ChildRules(fix =>
        {
            fix.RuleFor(item => item.Latitude).InclusiveBetween(-90m, 90m);
            fix.RuleFor(item => item.Longitude).InclusiveBetween(-180m, 180m);
            fix.RuleFor(item => item.SpeedKmh).InclusiveBetween(0m, 300m).When(item => item.SpeedKmh is not null);
            fix.RuleFor(item => item.Heading).InclusiveBetween(0m, 360m).When(item => item.Heading is not null);
            fix.RuleFor(item => item.AccuracyMeters).InclusiveBetween(0m, 100000m).When(item => item.AccuracyMeters is not null);
        });
    }
}
