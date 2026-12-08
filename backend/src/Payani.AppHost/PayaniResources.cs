namespace Payani.AppHost;

/// <summary>Resource names. Connection strings reach services as ConnectionStrings__{resource name}.</summary>
internal static class PayaniResources
{
    public const string SqlServer = "sqlserver";
    public const string RabbitMq = "rabbitmq";
    public const string Redis = "redis";
    public const string Seq = "seq";
    public const string Gateway = "gateway";
    public const string Migrator = "dbmigrator";

    /// <summary>Every service database. The SQL scripts in infra/sql create the same databases.</summary>
    public static readonly IReadOnlyList<ServiceDatabase> Databases =
    [
        new("identitydb", "IdentityDb"),
        new("fleetdb", "FleetDb"),
        new("tripdb", "TripDb"),
        new("bookingdb", "BookingDb"),
        new("paymentdb", "PaymentDb"),
        new("trackingdb", "TrackingDb"),
        new("notifydb", "NotifyDb"),
        new("reportdb", "ReportDb"),
    ];

    /// <summary>Creates the database if it is missing, with the UTF-8 collation and read-committed snapshot.</summary>
    public static string CreateDatabaseScript(string databaseName) => $"""
        IF DB_ID(N'{databaseName}') IS NULL
        BEGIN
            CREATE DATABASE [{databaseName}] COLLATE Latin1_General_100_CI_AS_SC_UTF8;
        END;
        IF EXISTS (SELECT 1 FROM sys.databases WHERE name = N'{databaseName}' AND is_read_committed_snapshot_on = 0)
        BEGIN
            ALTER DATABASE [{databaseName}] SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;
        END;
        """;
}

internal sealed record ServiceDatabase(string ResourceName, string DatabaseName);
