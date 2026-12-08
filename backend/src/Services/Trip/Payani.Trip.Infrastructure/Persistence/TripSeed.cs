using Microsoft.EntityFrameworkCore;
using Payani.BuildingBlocks.Contracts.Common;
using Payani.BuildingBlocks.Contracts.Seed;
using Payani.Trip.Domain;
using T = Payani.BuildingBlocks.Contracts.Seed.DemoData.Trip;

namespace Payani.Trip.Infrastructure.Persistence;

/// <summary>
/// Reference data: Northern and Eastern towns, Colombo and Kandy, BIA (Katunayake) and Jaffna (Palaly) airports,
/// the Jaffna ⇄ Colombo A9 routes, a 49-seat bus and a 14-seat van layout, the demo owner's schedules, the default
/// cancellation policy, the booking fee, a festive pricing rule and airport transfer rates.
/// Demo trips are generated from the schedules by the database migrator (they depend on today's date).
/// </summary>
internal static class TripSeed
{
    private static readonly DateTime SeededAt = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly SeedDate = new(2026, 12, 1);

    public static void Apply(ModelBuilder modelBuilder)
    {
        SeedStops(modelBuilder);
        SeedRoutes(modelBuilder);
        SeedLayouts(modelBuilder);
        SeedSchedules(modelBuilder);
        SeedCommercialRules(modelBuilder);
        SeedFleetCopies(modelBuilder);
    }

    /// <summary>The demo owner, vehicles and driver as Fleet Service approved them (normally filled by events).</summary>
    private static void SeedFleetCopies(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Operator>().HasData(new
        {
            OwnerId = DemoData.Fleet.Owner,
            BusinessName = "Yarl Express",
            IsActive = true,
            UpdatedAt = SeededAt,
        });
        modelBuilder.Entity<FleetVehicle>().HasData(
            FleetVehicleRow(DemoData.Fleet.Bus, "NP ND-1234", VehicleType.Bus, 49),
            FleetVehicleRow(DemoData.Fleet.SharedVan, "NP PH-5678", VehicleType.Van, 14),
            FleetVehicleRow(DemoData.Fleet.PrivateVan, "NP PJ-9012", VehicleType.Van, 8));
        modelBuilder.Entity<FleetDriver>().HasData(new
        {
            DriverId = DemoData.Fleet.Driver,
            OwnerId = DemoData.Fleet.Owner,
            FullName = "Demo Driver",
            PhoneNumber = DemoData.Phones.Driver,
            UpdatedAt = SeededAt,
        });
    }

    private static object FleetVehicleRow(Guid id, string plate, VehicleType type, int seats) => new
    {
        VehicleId = id,
        OwnerId = DemoData.Fleet.Owner,
        RegistrationNumber = plate,
        VehicleType = type,
        SeatCount = seats,
        HasAirConditioning = true,
        IsActive = true,
        UpdatedAt = SeededAt,
    };

    private static void SeedStops(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Stop>().HasData(
            Stop(T.StopJaffna, "JAF", "Jaffna", "யாழ்ப்பாணம்", "යාපනය", "Jaffna", StopType.City, 9.661500m, 80.025500m),
            Stop(T.StopKilinochchi, "KIL", "Kilinochchi", "கிளிநொச்சி", "කිලිනොච්චිය", "Kilinochchi", StopType.City, 9.380300m, 80.377000m),
            Stop(T.StopVavuniya, "VAV", "Vavuniya", "வவுனியா", "වවුනියාව", "Vavuniya", StopType.City, 8.751400m, 80.497100m),
            Stop(T.StopAnuradhapura, "ANU", "Anuradhapura", "அனுராதபுரம்", "අනුරාධපුරය", "Anuradhapura", StopType.City, 8.311400m, 80.403700m),
            Stop(T.StopKurunegala, "KUR", "Kurunegala", "குருநாகல்", "කුරුණෑගල", "Kurunegala", StopType.City, 7.486300m, 80.364700m),
            Stop(T.StopColombo, "CMB", "Colombo", "கொழும்பு", "කොළඹ", "Colombo", StopType.City, 6.927100m, 79.861200m),
            Stop(T.StopPointPedro, "PTP", "Point Pedro", "பருத்தித்துறை", "පේදුරුතුඩුව", "Jaffna", StopType.City, 9.816700m, 80.233300m),
            Stop(T.StopTrincomalee, "TRI", "Trincomalee", "திருகோணமலை", "ත්‍රිකුණාමලය", "Trincomalee", StopType.City, 8.587400m, 81.215200m),
            Stop(T.StopBatticaloa, "BAT", "Batticaloa", "மட்டக்களப்பு", "මඩකලපුව", "Batticaloa", StopType.City, 7.731000m, 81.674700m),
            Stop(T.StopKandy, "KAN", "Kandy", "கண்டி", "මහනුවර", "Kandy", StopType.City, 7.290600m, 80.633700m),
            Stop(T.AirportBia, "BIA", "Bandaranaike International Airport (Katunayake)", "பண்டாரநாயக்க சர்வதேச விமான நிலையம் (கட்டுநாயக்க)", "බණ්ඩාරනායක ජාත්‍යන්තර ගුවන්තොටුපළ (කටුනායක)", "Gampaha", StopType.Airport, 7.180800m, 79.884100m, "CMB"),
            Stop(T.AirportPalaly, "PAL", "Jaffna International Airport (Palaly)", "யாழ்ப்பாணம் சர்வதேச விமான நிலையம் (பலாலி)", "යාපනය ජාත්‍යන්තර ගුවන්තොටුපළ (පලාලි)", "Jaffna", StopType.Airport, 9.792300m, 80.070000m, "JAF"));

        modelBuilder.Entity<PickupPoint>().HasData(
            Point("35000000-0000-4000-8000-000000000001", T.StopJaffna, 1, "Jaffna Central Bus Stand", "யாழ் மத்திய பேருந்து நிலையம்", "යාපනය මධ්‍යම බස් නැවතුම්පොළ", "Hospital Road", 9.665000m, 80.011000m),
            Point("35000000-0000-4000-8000-000000000002", T.StopJaffna, 2, "Nallur Kandaswamy Temple", "நல்லூர் கந்தசுவாமி கோவில்", "නල්ලූර් කන්දසාමි කෝවිල", "Point Pedro Road, main gate", 9.674700m, 80.029600m),
            Point("35000000-0000-4000-8000-000000000003", T.StopJaffna, 3, "Chunnakam Junction", "சுன்னாகம் சந்தி", "චුන්නාකම් හන්දිය", "KKS Road", 9.745000m, 80.027000m),
            Point("35000000-0000-4000-8000-000000000011", T.StopKilinochchi, 1, "Kilinochchi Bus Stand", "கிளிநொச்சி பேருந்து நிலையம்", "කිලිනොච්චිය බස් නැවතුම්පොළ", "A9 Road", 9.394000m, 80.400000m),
            Point("35000000-0000-4000-8000-000000000021", T.StopVavuniya, 1, "Vavuniya New Bus Stand", "வவுனியா புதிய பேருந்து நிலையம்", "වවුනියාව නව බස් නැවතුම්පොළ", "Station Road", 8.754200m, 80.498200m),
            Point("35000000-0000-4000-8000-000000000051", T.StopColombo, 1, "Wellawatte (Savoy Cinema)", "வெள்ளவத்தை (சவோய் சினிமா)", "වැල්ලවත්ත (සැවෝයි සිනමාහල)", "Galle Road", 6.874700m, 79.860600m),
            Point("35000000-0000-4000-8000-000000000052", T.StopColombo, 2, "Pettah (Bastian Mawatha)", "புறக்கோட்டை (பஸ்தியன் மாவத்தை)", "පිටකොටුව (බස්තියන් මාවත)", "Private bus stand", 6.934500m, 79.854000m),
            Point("35000000-0000-4000-8000-000000000053", T.StopColombo, 3, "Kotahena", "கொட்டாஞ்சேனை", "කොටහේන", "St. Lucia's Cathedral", 6.946000m, 79.861000m));
    }

    private static void SeedRoutes(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Route>().HasData(
            Route(T.RouteJaffnaColombo, "JAF-CMB", "jaffna-to-colombo", "Jaffna to Colombo (A9)", T.StopJaffna, T.StopColombo),
            Route(T.RouteColomboJaffna, "CMB-JAF", "colombo-to-jaffna", "Colombo to Jaffna (A9)", T.StopColombo, T.StopJaffna));

        (Guid Stop, int Minutes, decimal Km)[] northToSouth =
        [
            (T.StopJaffna, 0, 0m),
            (T.StopKilinochchi, 75, 68m),
            (T.StopVavuniya, 165, 143m),
            (T.StopAnuradhapura, 235, 195m),
            (T.StopKurunegala, 365, 310m),
            (T.StopColombo, 480, 396m),
        ];

        var stops = new List<object>();
        for (var i = 0; i < northToSouth.Length; i++)
        {
            var leg = northToSouth[i];
            stops.Add(RouteStop(T.RouteJaffnaColombo, leg.Stop, i + 1, leg.Minutes, leg.Km, allowsPickup: i < northToSouth.Length - 1, allowsDrop: i > 0));

            var reverse = northToSouth[northToSouth.Length - 1 - i];
            stops.Add(RouteStop(T.RouteColomboJaffna, reverse.Stop, i + 1, 480 - reverse.Minutes, 396m - reverse.Km, allowsPickup: i < northToSouth.Length - 1, allowsDrop: i > 0));
        }

        modelBuilder.Entity<RouteStop>().HasData(stops);
    }

    private static void SeedLayouts(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SeatLayout>().HasData(
            Layout(T.LayoutBus49, "Bus 49 seats (2+2, back row 5)", VehicleType.Bus, rows: 13, columns: 5, seatCount: 49),
            Layout(T.LayoutVan14, "Van 14 seats (KDH high roof)", VehicleType.Van, rows: 5, columns: 4, seatCount: 14));

        modelBuilder.Entity<LayoutSeat>().HasData(BusSeats(T.LayoutBus49).Concat(VanSeats(T.LayoutVan14)));
    }

    /// <summary>Row 1: door (left) and driver (right). Rows 2-12: seats 1-44, two each side of the aisle. Row 13: seats 45-49.</summary>
    internal static IEnumerable<object> BusSeats(Guid layoutId)
    {
        yield return Cell(layoutId, "DOOR", 1, 1, SeatType.Door, isWindow: false);
        yield return Cell(layoutId, "DRIVER", 1, 5, SeatType.Driver, isWindow: false);

        var number = 1;
        for (var row = 2; row <= 12; row++)
        {
            foreach (var column in new[] { 1, 2, 4, 5 })
            {
                yield return Cell(layoutId, number.ToString(System.Globalization.CultureInfo.InvariantCulture), row, column, SeatType.Standard, isWindow: column is 1 or 5);
                number++;
            }
        }

        for (var column = 1; column <= 5; column++)
        {
            yield return Cell(layoutId, number.ToString(System.Globalization.CultureInfo.InvariantCulture), 13, column, SeatType.Standard, isWindow: column is 1 or 5);
            number++;
        }
    }

    /// <summary>Row 1: seat 1 beside the driver. Rows 2-4: three seats with an aisle. Row 5: four seats across.</summary>
    internal static IEnumerable<object> VanSeats(Guid layoutId)
    {
        yield return Cell(layoutId, "1", 1, 1, SeatType.Standard, isWindow: true);
        yield return Cell(layoutId, "DRIVER", 1, 4, SeatType.Driver, isWindow: false);

        var number = 2;
        for (var row = 2; row <= 4; row++)
        {
            foreach (var column in new[] { 1, 2, 4 })
            {
                yield return Cell(layoutId, number.ToString(System.Globalization.CultureInfo.InvariantCulture), row, column, SeatType.Standard, isWindow: column is 1 or 4);
                number++;
            }
        }

        for (var column = 1; column <= 4; column++)
        {
            yield return Cell(layoutId, number.ToString(System.Globalization.CultureInfo.InvariantCulture), 5, column, SeatType.Standard, isWindow: column is 1 or 4);
            number++;
        }
    }

    private static void SeedSchedules(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Schedule>().HasData(
            Schedule(T.ScheduleNightBusJaffnaColombo, T.RouteJaffnaColombo, DemoData.Fleet.Bus, T.LayoutBus49, TripType.Bus, new TimeOnly(21, 30), 480, 3200m),
            Schedule(T.ScheduleNightBusColomboJaffna, T.RouteColomboJaffna, DemoData.Fleet.Bus, T.LayoutBus49, TripType.Bus, new TimeOnly(21, 0), 480, 3200m),
            Schedule(T.ScheduleVanJaffnaColombo, T.RouteJaffnaColombo, DemoData.Fleet.SharedVan, T.LayoutVan14, TripType.SharedVan, new TimeOnly(6, 0), 420, 4500m));
    }

    private static void SeedCommercialRules(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CancellationPolicy>().HasData(new
        {
            Id = T.DefaultCancellationPolicy,
            Name = "Standard (90% / 50% / 0%)",
            IsDefault = true,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });
        modelBuilder.Entity<CancellationPolicyRule>().HasData(
            new { PolicyId = T.DefaultCancellationPolicy, MinHoursBeforeDeparture = 24, RefundPercent = 90m },
            new { PolicyId = T.DefaultCancellationPolicy, MinHoursBeforeDeparture = 6, RefundPercent = 50m },
            new { PolicyId = T.DefaultCancellationPolicy, MinHoursBeforeDeparture = 0, RefundPercent = 0m });

        modelBuilder.Entity<BookingFeeRule>().HasData(
            new { Id = Guid.Parse("36000000-0000-4000-8000-000000000001"), FeePerSeat = 50m, EffectiveFrom = SeedDate, CreatedAt = SeededAt, CreatedBy = "seed", IsDeleted = false },
            new { Id = Guid.Parse("36000000-0000-4000-8000-000000000002"), TripType = (TripType?)TripType.PrivateHire, FeePerSeat = 0m, EffectiveFrom = SeedDate, CreatedAt = SeededAt, CreatedBy = "seed", IsDeleted = false },
            new { Id = Guid.Parse("36000000-0000-4000-8000-000000000003"), TripType = (TripType?)TripType.AirportTransfer, FeePerSeat = 0m, EffectiveFrom = SeedDate, CreatedAt = SeededAt, CreatedBy = "seed", IsDeleted = false });

        modelBuilder.Entity<PricingRule>().HasData(new
        {
            Id = Guid.Parse("37000000-0000-4000-8000-000000000001"),
            Name = "Christmas and New Year +10%",
            Days = DaysOfWeek.Daily,
            ValidFrom = new DateOnly(2026, 12, 20),
            ValidTo = new DateOnly(2027, 1, 5),
            AdjustmentType = PriceAdjustmentType.Percent,
            Value = 10m,
            Priority = 10,
            IsActive = true,
            CreatedAt = SeededAt,
            CreatedBy = "seed",
            IsDeleted = false,
        });

        modelBuilder.Entity<TransferRate>().HasData(
            Transfer("38000000-0000-4000-8000-000000000001", T.AirportBia, T.StopJaffna, "Jaffna town", 38000m),
            Transfer("38000000-0000-4000-8000-000000000002", T.AirportBia, T.StopColombo, "Colombo city (Colombo 1-15)", 9000m),
            Transfer("38000000-0000-4000-8000-000000000003", T.AirportPalaly, T.StopJaffna, "Jaffna town (within 5 km)", 5500m),
            Transfer("38000000-0000-4000-8000-000000000004", T.AirportPalaly, T.StopPointPedro, "Point Pedro", 6500m));
    }

    private static object Stop(Guid id, string code, string en, string ta, string si, string district, StopType type, decimal lat, decimal lng, string? airportCode = null) => new
    {
        Id = id,
        Code = code,
        NameEn = en,
        NameTa = ta,
        NameSi = si,
        District = district,
        StopType = type,
        Latitude = lat,
        Longitude = lng,
        AirportCode = airportCode,
        IsActive = true,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };

    private static object Point(string id, Guid stopId, int order, string en, string ta, string si, string landmark, decimal lat, decimal lng) => new
    {
        Id = Guid.Parse(id),
        StopId = stopId,
        NameEn = en,
        NameTa = ta,
        NameSi = si,
        Landmark = landmark,
        Latitude = lat,
        Longitude = lng,
        SortOrder = order,
        IsActive = true,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };

    private static object Route(Guid id, string code, string slug, string name, Guid from, Guid to) => new
    {
        Id = id,
        Code = code,
        Slug = slug,
        Name = name,
        FromStopId = from,
        ToStopId = to,
        DistanceKm = 396m,
        EstimatedDurationMinutes = 480,
        IsActive = true,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };

    private static object RouteStop(Guid routeId, Guid stopId, int sequence, int minutes, decimal km, bool allowsPickup, bool allowsDrop) => new
    {
        RouteId = routeId,
        StopId = stopId,
        Sequence = sequence,
        MinutesFromStart = minutes,
        DistanceFromStartKm = km,
        AllowsPickup = allowsPickup,
        AllowsDrop = allowsDrop,
    };

    private static object Layout(Guid id, string name, VehicleType type, int rows, int columns, int seatCount) => new
    {
        Id = id,
        Name = name,
        VehicleType = type,
        Rows = rows,
        Columns = columns,
        Decks = 1,
        SeatCount = seatCount,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };

    private static object Cell(Guid layoutId, string label, int row, int column, SeatType type, bool isWindow) => new
    {
        LayoutId = layoutId,
        SeatNumber = label,
        Deck = 1,
        Row = row,
        Column = column,
        SeatType = type,
        IsWindow = isWindow,
        IsBookable = type is SeatType.Standard or SeatType.Sleeper,
        LadiesOnly = false,
    };

    private static object Schedule(Guid id, Guid routeId, Guid vehicleId, Guid layoutId, TripType type, TimeOnly departure, int minutes, decimal price) => new
    {
        Id = id,
        OwnerId = DemoData.Fleet.Owner,
        RouteId = routeId,
        VehicleId = vehicleId,
        DefaultDriverId = (Guid?)DemoData.Fleet.Driver,
        SeatLayoutId = layoutId,
        TripType = type,
        DepartureTimeLocal = departure,
        DurationMinutes = minutes,
        Days = DaysOfWeek.Daily,
        ValidFrom = SeedDate,
        SeatPrice = price,
        HasAirConditioning = true,
        IsActive = true,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };

    private static object Transfer(string id, Guid airport, Guid destination, string description, decimal price) => new
    {
        Id = Guid.Parse(id),
        OwnerId = DemoData.Fleet.Owner,
        AirportStopId = airport,
        DestinationStopId = (Guid?)destination,
        Destination = description,
        VehicleType = VehicleType.Van,
        MaxPassengers = 8,
        Price = price,
        HasAirConditioning = true,
        IsActive = true,
        CreatedAt = SeededAt,
        CreatedBy = "seed",
        IsDeleted = false,
    };
}
