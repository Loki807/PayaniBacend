namespace Payani.BuildingBlocks.Domain;

/// <summary>Something that happened inside one aggregate. Domain events stay inside a service.</summary>
public interface IDomainEvent
{
    DateTime OccurredAtUtc { get; }
}
