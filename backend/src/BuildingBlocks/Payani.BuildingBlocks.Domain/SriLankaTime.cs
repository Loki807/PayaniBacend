namespace Payani.BuildingBlocks.Domain;

/// <summary>
/// Times are stored in UTC and shown in Asia/Colombo (UTC+05:30, no daylight saving).
/// </summary>
public static class SriLankaTime
{
    public const string TimeZoneId = "Asia/Colombo";

    private static readonly Lazy<TimeZoneInfo> Zone = new(ResolveZone);

    public static TimeZoneInfo TimeZone => Zone.Value;

    public static DateTime ToLocal(DateTime utc)
    {
        if (utc.Kind == DateTimeKind.Local)
        {
            throw new ArgumentException("Pass a UTC or unspecified (assumed UTC) time.", nameof(utc));
        }

        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);
    }

    public static DateTime ToUtc(DateTime colomboLocal)
    {
        var unspecified = DateTime.SpecifyKind(colomboLocal, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, TimeZone);
    }

    public static DateTimeOffset ToLocalOffset(DateTime utc)
    {
        var local = ToLocal(utc);
        return new DateTimeOffset(local, TimeZone.GetUtcOffset(local));
    }

    private static TimeZoneInfo ResolveZone()
    {
        // .NET on Linux and on Windows (with ICU) both accept the IANA id; "Sri Lanka Standard Time" is the Windows id.
        if (TimeZoneInfo.TryFindSystemTimeZoneById(TimeZoneId, out var zone))
        {
            return zone;
        }

        if (TimeZoneInfo.TryFindSystemTimeZoneById("Sri Lanka Standard Time", out zone))
        {
            return zone;
        }

        return TimeZoneInfo.CreateCustomTimeZone(TimeZoneId, TimeSpan.FromHours(5.5), "Sri Lanka", "Sri Lanka Standard Time");
    }
}
