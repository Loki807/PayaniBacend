using Hangfire;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Builder;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Payani.BuildingBlocks.Infrastructure.Jobs;

/// <summary>Background job switches shared by every service (section "Jobs").</summary>
public class JobOptions
{
    public const string SectionName = "Jobs";

    /// <summary>Runs the Hangfire server in this process. Turn off in tests or when another instance runs jobs.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Shows the Hangfire dashboard at /hangfire (Development only, never in production).</summary>
    public bool Dashboard { get; set; }
}

public static class HangfireExtensions
{
    public const string Schema = "hangfire";

    /// <summary>
    /// Adds Hangfire with its tables in the service's own database (schema "hangfire") when Jobs:Enabled is true.
    /// Returns whether jobs run in this process.
    /// </summary>
    public static bool AddPayaniHangfire(this IHostApplicationBuilder builder, string serviceName, string connectionName, int workerCount = 2)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = builder.Configuration.GetSection(JobOptions.SectionName).Get<JobOptions>() ?? new JobOptions();
        if (!options.Enabled)
        {
            return false;
        }

        var connectionString = builder.Configuration.GetConnectionString(connectionName)
            ?? throw new InvalidOperationException($"Connection string '{connectionName}' is missing.");
        builder.Services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(
                () => new SqlConnection(connectionString),
                new SqlServerStorageOptions
                {
                    SchemaName = Schema,
                    PrepareSchemaIfNecessary = true,
                    QueuePollInterval = TimeSpan.FromSeconds(15),
                }));
        builder.Services.AddHangfireServer(server =>
        {
            server.ServerName = $"{serviceName}-{Environment.MachineName}";
            server.WorkerCount = workerCount;
        });
        return true;
    }

    /// <summary>The dashboard at /hangfire, in Development only (its default filter allows local requests only).</summary>
    public static WebApplication UsePayaniHangfireDashboard(this WebApplication app, JobOptions options)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Enabled && options.Dashboard && app.Environment.IsDevelopment())
        {
            app.UseHangfireDashboard("/hangfire");
        }

        return app;
    }
}
