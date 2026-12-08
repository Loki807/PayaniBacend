using Payani.BuildingBlocks.Domain;

namespace Payani.BuildingBlocks.Tests.Domain;

public sealed class EntityTests
{
    [Fact]
    public void Entities_with_same_type_and_id_are_equal()
    {
        var id = Guid.NewGuid();

        (new Stop(id) == new Stop(id)).ShouldBeTrue();
    }

    [Fact]
    public void Entities_with_different_types_are_not_equal()
    {
        var id = Guid.NewGuid();

        new Stop(id).Equals(new PickupPoint(id)).ShouldBeFalse();
    }

    [Fact]
    public void Empty_id_is_rejected()
    {
        Should.Throw<ArgumentException>(() => new Stop(Guid.Empty));
    }

    [Fact]
    public void Aggregate_collects_and_clears_domain_events()
    {
        var route = new Route(Guid.NewGuid());

        route.Rename("Jaffna - Colombo");

        route.DomainEvents.Count.ShouldBe(1);
        route.DomainEvents.Single().ShouldBeOfType<RouteRenamed>().Name.ShouldBe("Jaffna - Colombo");

        route.ClearDomainEvents();
        route.DomainEvents.ShouldBeEmpty();
    }

    private sealed class Stop(Guid id) : Entity(id);

    private sealed class PickupPoint(Guid id) : Entity(id);

    private sealed record RouteRenamed(string Name, DateTime OccurredAtUtc) : IDomainEvent;

    private sealed class Route(Guid id) : AggregateRoot(id)
    {
        public string Name { get; private set; } = string.Empty;

        public void Rename(string name)
        {
            Name = name;
            Raise(new RouteRenamed(name, DateTime.UtcNow));
        }
    }
}
