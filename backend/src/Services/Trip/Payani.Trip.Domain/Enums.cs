namespace Payani.Trip.Domain;

public enum StopType
{
    City = 1,
    BusStand = 2,
    Airport = 3,
    Landmark = 4,
}

public enum TripStatus
{
    /// <summary>Open for booking.</summary>
    Scheduled = 1,
    Boarding = 2,
    InProgress = 3,
    Completed = 4,
    Cancelled = 5,
}

public enum SeatType
{
    Standard = 1,
    Sleeper = 2,
    Driver = 10,
    Door = 11,
    Aisle = 12,
}

public enum PriceAdjustmentType
{
    Percent = 1,
    FixedAmount = 2,
}

/// <summary>Days a schedule runs (flags, Monday = 1 ... Sunday = 64).</summary>
[Flags]
public enum DaysOfWeek
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
    Weekdays = Monday | Tuesday | Wednesday | Thursday | Friday,
    Weekend = Saturday | Sunday,
    Daily = Weekdays | Weekend,
}

public static class DaysOfWeekExtensions
{
    public static bool Includes(this DaysOfWeek days, DayOfWeek day) => (days & day.ToFlag()) != 0;

    public static DaysOfWeek ToFlag(this DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => DaysOfWeek.Monday,
        DayOfWeek.Tuesday => DaysOfWeek.Tuesday,
        DayOfWeek.Wednesday => DaysOfWeek.Wednesday,
        DayOfWeek.Thursday => DaysOfWeek.Thursday,
        DayOfWeek.Friday => DaysOfWeek.Friday,
        DayOfWeek.Saturday => DaysOfWeek.Saturday,
        _ => DaysOfWeek.Sunday,
    };
}
