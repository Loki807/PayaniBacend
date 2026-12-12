using System.Net.Http.Headers;
using System.Security.Cryptography;
using MassTransit;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Payani.BuildingBlocks.Contracts.Security;
using Payani.Reporting.Infrastructure.Persistence;
using Payani.ServiceDefaults.Security;
using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(Payani.Reporting.IntegrationTests.ReportingApiFactory))]

namespace Payani.Reporting.IntegrationTests;

/// <summary>The real Reporting API on a real SQL Server container (needs Docker), with the in-memory message bus.</summary>
public sealed class ReportingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _sqlServer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    public async ValueTask InitializeAsync()
    {
        await _sqlServer.StartAsync();

        // Like infra/sql/00-create-databases.sql and the AppHost: readers see the last committed row instead of waiting.
        await using (var connection = new Microsoft.Data.SqlClient.SqlConnection(_sqlServer.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE DATABASE [ReportDb]; ALTER DATABASE [ReportDb] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;";
            await command.ExecuteNonQueryAsync();
        }

        _ = Server;
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _sqlServer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var sql = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(_sqlServer.GetConnectionString()) { InitialCatalog = "ReportDb" };
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:reportdb", sql.ConnectionString);
        builder.UseSetting("Messaging:Transport", "InMemory");
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Jwt:SigningKey", Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        builder.UseSetting("Jobs:Enabled", "false");
    }

    public HttpClient ClientFor(params string[] roles)
    {
        var client = CreateClient();
        var token = Services.GetRequiredService<IJwtTokenIssuer>().CreateAccessToken(new TokenSubject(Guid.NewGuid(), "+94770000000", roles)).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    public HttpClient Admin() => ClientFor(PayaniRoles.Operations);

    public HttpClient Finance() => ClientFor(PayaniRoles.Finance);

    public Task PublishAsync<T>(T message)
        where T : class => Services.GetRequiredService<IBus>().Publish(message, TestContext.Current.CancellationToken);

    public async Task WaitUntilAsync(Func<ReportingDbContext, Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            using var scope = Services.CreateScope();
            if (await condition(scope.ServiceProvider.GetRequiredService<ReportingDbContext>()))
            {
                return;
            }

            await Task.Delay(100, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException("The event was not handled in time.");
    }
}
