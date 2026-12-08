namespace Payani.AppHost;

/// <summary>Resource names. Connection strings reach services as ConnectionStrings__{resource name}.</summary>
internal static class PayaniResources
{
    public const string SqlServer = "sqlserver";
    public const string RabbitMq = "rabbitmq";
    public const string Redis = "redis";
    public const string Seq = "seq";
    public const string Gateway = "gateway";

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
}

internal sealed record ServiceDatabase(string ResourceName, string DatabaseName);
