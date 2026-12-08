using Payani.BuildingBlocks.Domain;

namespace Payani.BuildingBlocks.Tests.Domain;

public sealed class SriLankaTimeTests
{
    [Fact]
    public void Utc_is_shown_five_and_a_half_hours_ahead()
    {
        var utc = new DateTime(2026, 12, 24, 16, 0, 0, DateTimeKind.Utc);

        SriLankaTime.ToLocal(utc).ShouldBe(new DateTime(2026, 12, 24, 21, 30, 0));
    }

    [Fact]
    public void Colombo_departure_time_is_stored_as_utc()
    {
        // A 21:30 night bus from Jaffna on 24 December leaves at 16:00 UTC.
        var utc = SriLankaTime.ToUtc(new DateTime(2026, 12, 24, 21, 30, 0));

        utc.ShouldBe(new DateTime(2026, 12, 24, 16, 0, 0, DateTimeKind.Utc));
        utc.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Fact]
    public void Local_offset_is_plus_0530()
    {
        SriLankaTime.ToLocalOffset(DateTime.UtcNow).Offset.ShouldBe(TimeSpan.FromHours(5.5));
    }
}
