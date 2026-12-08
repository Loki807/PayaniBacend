using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Infrastructure.Persistence;

namespace Payani.BuildingBlocks.IntegrationTests;

/// <summary>Audit columns, soft delete and optimistic concurrency against a real SQL Server.</summary>
public sealed class AuditingInterceptorTests(InfrastructureFixture infrastructure)
{
    private static readonly Guid AdminId = Guid.Parse("8f5b3c1e-0000-4000-8000-000000000001");
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 8, 6, 30, 0, TimeSpan.Zero));

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Insert_sets_created_audit_columns_in_utc()
    {
        var id = Guid.NewGuid();
        await using (var context = CreateContext())
        {
            context.Routes.Add(new TestRoute(id, "Jaffna - Colombo") { DepartureUtc = new DateTime(2026, 12, 24, 16, 0, 0, DateTimeKind.Utc) });
            await context.SaveChangesAsync(Token);
        }

        await using var verify = CreateContext();
        var route = await verify.Routes.SingleAsync(entity => entity.Id == id, Token);
        route.CreatedAt.ShouldBe(_time.GetUtcNow().UtcDateTime);
        route.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
        route.DepartureUtc.Kind.ShouldBe(DateTimeKind.Utc);
        route.CreatedBy.ShouldBe(AdminId.ToString());
        route.UpdatedAt.ShouldBeNull();
        route.RowVersion.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Update_sets_updated_audit_columns()
    {
        var id = await InsertAsync("Jaffna - Colombo");

        _time.Advance(TimeSpan.FromHours(1));
        await using (var context = CreateContext())
        {
            var route = await context.Routes.SingleAsync(entity => entity.Id == id, Token);
            route.Rename("Jaffna - Colombo (A9)");
            await context.SaveChangesAsync(Token);
        }

        await using var verify = CreateContext();
        var updated = await verify.Routes.SingleAsync(entity => entity.Id == id, Token);
        updated.Name.ShouldBe("Jaffna - Colombo (A9)");
        updated.UpdatedAt.ShouldBe(_time.GetUtcNow().UtcDateTime);
        updated.UpdatedBy.ShouldBe(AdminId.ToString());
    }

    [Fact]
    public async Task Delete_is_a_soft_delete_hidden_by_the_query_filter()
    {
        var id = await InsertAsync("Kandy - Colombo");

        await using (var context = CreateContext())
        {
            var route = await context.Routes.SingleAsync(entity => entity.Id == id, Token);
            context.Routes.Remove(route);
            await context.SaveChangesAsync(Token);
        }

        await using var verify = CreateContext();
        (await verify.Routes.AnyAsync(entity => entity.Id == id, Token)).ShouldBeFalse();
        var deleted = await verify.Routes.IgnoreQueryFilters().SingleAsync(entity => entity.Id == id, Token);
        deleted.IsDeleted.ShouldBeTrue();
        deleted.DeletedAt.ShouldBe(_time.GetUtcNow().UtcDateTime);
        deleted.DeletedBy.ShouldBe(AdminId.ToString());
    }

    [Fact]
    public async Task Concurrent_updates_are_detected_by_rowversion()
    {
        var id = await InsertAsync("Vavuniya - Colombo");

        await using var first = CreateContext();
        await using var second = CreateContext();
        var firstCopy = await first.Routes.SingleAsync(entity => entity.Id == id, Token);
        var secondCopy = await second.Routes.SingleAsync(entity => entity.Id == id, Token);

        firstCopy.Rename("First writer");
        await first.SaveChangesAsync(Token);

        secondCopy.Rename("Second writer");
        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Token));
    }

    private async Task<Guid> InsertAsync(string name)
    {
        var id = Guid.NewGuid();
        await using var context = CreateContext();
        context.Routes.Add(new TestRoute(id, name));
        await context.SaveChangesAsync(Token);
        return id;
    }

    private TestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlServer(infrastructure.SqlConnectionString)
            .AddInterceptors(new AuditingInterceptor(_time, new FixedCurrentUser(AdminId)))
            .Options;
        return new TestDbContext(options);
    }
}
