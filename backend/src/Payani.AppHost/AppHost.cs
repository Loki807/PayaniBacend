using Payani.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// ---- Secrets ----
// The SQL Server and RabbitMQ passwords and the JWT key are generated on first run and saved in the AppHost's
// user-secrets (Parameters:sqlserver-password, Parameters:rabbitmq-password, Parameters:jwt-signing-key).
// Set them yourself with dotnet user-secrets to use known values.
var rabbitUser = builder.AddParameter("rabbitmq-user", "payani");
var jwtSigningKey = builder.AddJwtSigningKeyParameter();

// ---- Infrastructure ----
var sqlServer = builder.AddSqlServer(PayaniResources.SqlServer, port: 1433)
    .WithImageTag("2022-latest")
    .WithDataVolume("payani-sqlserver-data")
    .WithLifetime(ContainerLifetime.Persistent);

// One SQL Server instance, one database per service (no service reads another service's database).
var databases = PayaniResources.Databases.ToDictionary(
    database => database.ResourceName,
    database => sqlServer.AddDatabase(database.ResourceName, database.DatabaseName));

var rabbitMq = builder.AddRabbitMQ(PayaniResources.RabbitMq, userName: rabbitUser, port: 5672)
    .WithManagementPlugin(port: 15672)
    .WithDataVolume("payani-rabbitmq-data")
    .WithLifetime(ContainerLifetime.Persistent);

var redis = builder.AddRedis(PayaniResources.Redis, port: 6379)
    .WithDataVolume("payani-redis-data")
    .WithLifetime(ContainerLifetime.Persistent);

var seq = builder.AddSeq(PayaniResources.Seq, port: 5341)
    .WithDataVolume("payani-seq-data")
    .WithLifetime(ContainerLifetime.Persistent);

// ---- Services ----
// Each service project is added here in its phase, for example:
// services.Add("identity", "../Services/Identity/Payani.Identity.Api/Payani.Identity.Api.csproj", "identitydb");
// Ports come from each project's Properties/launchSettings.json (gateway 5100, services 5101-5108).
var services = new PayaniServiceRegistry(builder, databases, rabbitMq, redis, seq, jwtSigningKey);

// ---- API gateway (the only entry point for the apps) ----
builder.AddDotnetProject(PayaniResources.Gateway, "../ApiGateway/Payani.ApiGateway/Payani.ApiGateway.csproj")
    .WithExternalHttpEndpoints()
    .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
    .WithReference(seq)
    .WithServiceReferences(services)
    .WithHttpHealthCheck("/health/ready");

await builder.Build().RunAsync();
