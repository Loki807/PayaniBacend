using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;
using Testcontainers.RabbitMq;

[assembly: AssemblyFixture(typeof(Payani.BuildingBlocks.IntegrationTests.InfrastructureFixture))]

namespace Payani.BuildingBlocks.IntegrationTests;

/// <summary>
/// Starts real SQL Server 2022 and RabbitMQ containers once for the whole test assembly (needs Docker).
/// </summary>
public sealed class InfrastructureFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    private readonly RabbitMqContainer _rabbitMq = new RabbitMqBuilder("rabbitmq:4-management")
        .WithUsername("payani")
        .WithPassword("payani-test")
        .Build();

    /// <summary>Connection string to a fresh database created for these tests.</summary>
    public string SqlConnectionString { get; private set; } = string.Empty;

    public string RabbitMqConnectionString => _rabbitMq.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_sqlServer.StartAsync(), _rabbitMq.StartAsync());

        var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString())
        {
            InitialCatalog = "PayaniBuildingBlocksTests",
        };
        SqlConnectionString = builder.ConnectionString;

        var options = new DbContextOptionsBuilder<TestDbContext>().UseSqlServer(SqlConnectionString).Options;
        await using var context = new TestDbContext(options);
        await context.Database.EnsureCreatedAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _sqlServer.DisposeAsync();
        await _rabbitMq.DisposeAsync();
    }
}
