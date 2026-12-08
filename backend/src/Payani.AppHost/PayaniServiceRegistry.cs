using Aspire.Hosting.Dotnet;

namespace Payani.AppHost;

/// <summary>
/// Wires a Payani microservice into the AppHost with the same conventions every time: its own database,
/// RabbitMQ, Redis, Seq, the shared JWT key and a readiness health check. It starts only after the database
/// migrator has finished. The gateway then gets a
/// service-discovery reference to it named "{service}-api".
/// </summary>
internal sealed class PayaniServiceRegistry(
    IDistributedApplicationBuilder builder,
    IReadOnlyDictionary<string, IResourceBuilder<SqlServerDatabaseResource>> databases,
    IResourceBuilder<RabbitMQServerResource> rabbitMq,
    IResourceBuilder<RedisResource> redis,
    IResourceBuilder<SeqResource> seq,
    IResourceBuilder<ParameterResource> jwtSigningKey,
    IResourceBuilder<DotnetProjectResource> migrator)
{
    private readonly List<IResourceBuilder<DotnetProjectResource>> _services = [];

    public IReadOnlyList<IResourceBuilder<DotnetProjectResource>> Services => _services;

    /// <param name="name">Short service name, for example "identity". The resource becomes "identity-api".</param>
    /// <param name="databaseResource">Database resource name from <see cref="PayaniResources.Databases"/>, for example "identitydb".</param>
    /// <param name="projectPath">Path of the service's Api project, relative to the AppHost folder.</param>
    /// <remarks>The HTTP port comes from the project's launchSettings.json (see docs/ports.md).</remarks>
    public IResourceBuilder<DotnetProjectResource> Add(string name, string projectPath, string databaseResource)
    {
        if (!databases.TryGetValue(databaseResource, out var database))
        {
            throw new ArgumentException($"Unknown database resource '{databaseResource}'.", nameof(databaseResource));
        }

        var service = builder.AddDotnetProject($"{name}-api", projectPath)
            .WithReference(database).WaitFor(database)
            .WithReference(rabbitMq).WaitFor(rabbitMq)
            .WithReference(redis).WaitFor(redis)
            .WithReference(seq)
            .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
            .WithEnvironment("Database__MigrateOnStartup", "false")
            .WaitForCompletion(migrator)
            .WithHttpHealthCheck("/health/ready");

        _services.Add(service);
        return service;
    }
}

internal static class PayaniServiceRegistryExtensions
{
    public static IResourceBuilder<DotnetProjectResource> WithServiceReferences(
        this IResourceBuilder<DotnetProjectResource> gateway,
        PayaniServiceRegistry registry)
    {
        foreach (var service in registry.Services)
        {
            gateway.WithReference(service).WaitFor(service);
        }

        return gateway;
    }

    /// <summary>
    /// A random 64-character signing key, generated on first run and saved in ~/.aspire/secrets,
    /// so tokens survive restarts. Set Parameters:jwt-signing-key yourself to share it with other tools.
    /// </summary>
    public static IResourceBuilder<ParameterResource> AddJwtSigningKeyParameter(this IDistributedApplicationBuilder builder) =>
        builder.AddParameter(
            "jwt-signing-key",
            new GenerateParameterDefault { MinLength = 64, Special = false },
            secret: true,
            persist: true);
}
