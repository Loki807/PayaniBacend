using Payani.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

// ---- Secrets ----
// The SQL Server and RabbitMQ passwords and the JWT key are generated on first run and saved in your
// user profile (~/.aspire/secrets/payani-apphost-*/Development.json): sqlserver-password, rabbitmq-password, jwt-signing-key.
// To use known values instead, set Parameters:<name> with dotnet user-secrets (user-secrets win).
var rabbitUser = builder.AddParameter("rabbitmq-user", "payani");
var jwtSigningKey = builder.AddJwtSigningKeyParameter();

// ---- Infrastructure ----
var sqlServer = builder.AddSqlServer(PayaniResources.SqlServer, port: 1433)
    .WithImageTag("2022-latest")
    .WithDataVolume("payani-sqlserver-data")
    .WithLifetime(ContainerLifetime.Persistent);

// One SQL Server instance, one database per service (no service reads another service's database).
// Same settings as infra/sql/00-create-databases.sql: UTF-8 collation (Tamil and Sinhala) and read-committed snapshot.
var databases = PayaniResources.Databases.ToDictionary(
    database => database.ResourceName,
    database => sqlServer.AddDatabase(database.ResourceName, database.DatabaseName)
        .WithCreationScript(PayaniResources.CreateDatabaseScript(database.DatabaseName)));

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

// ---- Database migrator ----
// Applies the migrations and seed data of all eight databases, creates 14 days of demo trips, then exits.
// Every service waits for it to finish, so services never migrate on their own under Aspire.
var migrator = builder.AddDotnetProject(PayaniResources.Migrator, "../Tools/Payani.DbMigrator/Payani.DbMigrator.csproj")
    .WithReference(seq)
    .WithEnvironment("Migrator__DemoTripDays", "14");
foreach (var database in databases.Values)
{
    migrator.WithReference(database).WaitFor(database);
}

// ---- Services ----
// Each service project is added here in its phase. Ports come from each project's Properties/launchSettings.json
// (gateway 5100, services 5101-5108).
var services = new PayaniServiceRegistry(builder, databases, rabbitMq, redis, seq, jwtSigningKey, migrator);
services.Add("identity", "../Services/Identity/Payani.Identity.Api/Payani.Identity.Api.csproj", "identitydb");
services.Add("fleet", "../Services/Fleet/Payani.Fleet.Api/Payani.Fleet.Api.csproj", "fleetdb");
var trip = services.Add("trip", "../Services/Trip/Payani.Trip.Api/Payani.Trip.Api.csproj", "tripdb");

// Booking asks Trip Service for the fare, seats and refund rules of the part of the trip being booked.
var booking = services.Add("booking", "../Services/Booking/Payani.Booking.Api/Payani.Booking.Api.csproj", "bookingdb")
    .WithReference(trip).WaitFor(trip);

// Payment runs the PayHere simulator in Development; set PayHere__* user-secrets on this project for the sandbox.
services.Add("payment", "../Services/Payment/Payani.Payment.Api/Payani.Payment.Api.csproj", "paymentdb");

// Tracking asks Booking Service whether a customer is booked on the trip they want to follow live.
services.Add("tracking", "../Services/Tracking/Payani.Tracking.Api/Payani.Tracking.Api.csproj", "trackingdb")
    .WithReference(booking).WaitFor(booking);

// Notification sends SMS through Text.lk, pushes through Expo and e-mail over SMTP. In Development SMS and e-mail are
// written to the log; set Sms__*, Email__* user-secrets on this project to send for real (see docs/setup.md).
services.Add("notification", "../Services/Notification/Payani.Notification.Api/Payani.Notification.Api.csproj", "notifydb");

// Reporting builds the admin dashboard from booking and payment events into its own ReportDb.
services.Add("reporting", "../Services/Reporting/Payani.Reporting.Api/Payani.Reporting.Api.csproj", "reportdb");

// ---- API gateway (the only entry point for the apps) ----
var gateway = builder.AddDotnetProject(PayaniResources.Gateway, "../ApiGateway/Payani.ApiGateway/Payani.ApiGateway.csproj")
    .WithExternalHttpEndpoints()
    .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
    .WithReference(seq)
    .WithServiceReferences(services)
    .WithHttpHealthCheck("/health/ready");

// Phones running the Expo apps reach the gateway over Wi-Fi at http://<this computer's LAN IP>:5100.
// Off by default because it opens port 5100 to the local network: run with Payani__GatewayOnLan=true.
if (string.Equals(builder.Configuration["Payani:GatewayOnLan"], "true", StringComparison.OrdinalIgnoreCase))
{
    gateway.WithEndpoint("http", endpoint =>
    {
        endpoint.IsProxied = false;
        endpoint.TargetPort = endpoint.Port;
        endpoint.TargetHost = "0.0.0.0";
    });
}

await builder.Build().RunAsync();
