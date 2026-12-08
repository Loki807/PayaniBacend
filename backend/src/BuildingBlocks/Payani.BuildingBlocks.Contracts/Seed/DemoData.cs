namespace Payani.BuildingBlocks.Contracts.Seed;

/// <summary>
/// Fixed ids of the demo and test data. Every service seeds its own rows with these ids so the data lines up
/// across databases (for example the demo owner's user in IdentityDb and the owner in FleetDb).
/// </summary>
public static class DemoData
{
    /// <summary>OTP code accepted for the test phone numbers below when Otp:EnableTestNumbers is true (never in production).</summary>
    public const string TestOtpCode = "123456";

    public static class Users
    {
        public static readonly Guid SuperAdmin = Guid.Parse("10000000-0000-4000-8000-000000000001");
        public static readonly Guid Operations = Guid.Parse("10000000-0000-4000-8000-000000000002");
        public static readonly Guid Finance = Guid.Parse("10000000-0000-4000-8000-000000000003");
        public static readonly Guid Support = Guid.Parse("10000000-0000-4000-8000-000000000004");
        public static readonly Guid Customer = Guid.Parse("10000000-0000-4000-8000-000000000010");
        public static readonly Guid DiasporaCustomer = Guid.Parse("10000000-0000-4000-8000-000000000011");
        public static readonly Guid Owner = Guid.Parse("10000000-0000-4000-8000-000000000020");
        public static readonly Guid Driver = Guid.Parse("10000000-0000-4000-8000-000000000030");
    }

    public static class Phones
    {
        public const string SuperAdmin = "+94770000001";
        public const string Operations = "+94770000002";
        public const string Finance = "+94770000003";
        public const string Support = "+94770000004";
        public const string Customer = "+94770000010";
        public const string DiasporaCustomer = "+447700900011";
        public const string Owner = "+94770000020";
        public const string Driver = "+94770000030";

        public static readonly IReadOnlyList<string> All =
            [SuperAdmin, Operations, Finance, Support, Customer, DiasporaCustomer, Owner, Driver];
    }

    public static class Fleet
    {
        public static readonly Guid Owner = Guid.Parse("20000000-0000-4000-8000-000000000001");
        public static readonly Guid Driver = Guid.Parse("20000000-0000-4000-8000-000000000101");
        public static readonly Guid Bus = Guid.Parse("20000000-0000-4000-8000-000000000201");
        public static readonly Guid SharedVan = Guid.Parse("20000000-0000-4000-8000-000000000202");
        public static readonly Guid PrivateVan = Guid.Parse("20000000-0000-4000-8000-000000000203");
    }

    public static class Trip
    {
        public static readonly Guid StopJaffna = Guid.Parse("30000000-0000-4000-8000-000000000001");
        public static readonly Guid StopKilinochchi = Guid.Parse("30000000-0000-4000-8000-000000000002");
        public static readonly Guid StopVavuniya = Guid.Parse("30000000-0000-4000-8000-000000000003");
        public static readonly Guid StopAnuradhapura = Guid.Parse("30000000-0000-4000-8000-000000000004");
        public static readonly Guid StopKurunegala = Guid.Parse("30000000-0000-4000-8000-000000000005");
        public static readonly Guid StopColombo = Guid.Parse("30000000-0000-4000-8000-000000000006");
        public static readonly Guid StopPointPedro = Guid.Parse("30000000-0000-4000-8000-000000000007");
        public static readonly Guid StopTrincomalee = Guid.Parse("30000000-0000-4000-8000-000000000008");
        public static readonly Guid StopBatticaloa = Guid.Parse("30000000-0000-4000-8000-000000000009");
        public static readonly Guid StopKandy = Guid.Parse("30000000-0000-4000-8000-000000000010");
        public static readonly Guid AirportBia = Guid.Parse("30000000-0000-4000-8000-000000000101");
        public static readonly Guid AirportPalaly = Guid.Parse("30000000-0000-4000-8000-000000000102");

        public static readonly Guid RouteJaffnaColombo = Guid.Parse("31000000-0000-4000-8000-000000000001");
        public static readonly Guid RouteColomboJaffna = Guid.Parse("31000000-0000-4000-8000-000000000002");

        public static readonly Guid LayoutBus49 = Guid.Parse("32000000-0000-4000-8000-000000000001");
        public static readonly Guid LayoutVan14 = Guid.Parse("32000000-0000-4000-8000-000000000002");

        public static readonly Guid ScheduleNightBusJaffnaColombo = Guid.Parse("33000000-0000-4000-8000-000000000001");
        public static readonly Guid ScheduleNightBusColomboJaffna = Guid.Parse("33000000-0000-4000-8000-000000000002");
        public static readonly Guid ScheduleVanJaffnaColombo = Guid.Parse("33000000-0000-4000-8000-000000000003");

        public static readonly Guid DefaultCancellationPolicy = Guid.Parse("34000000-0000-4000-8000-000000000001");
    }
}
