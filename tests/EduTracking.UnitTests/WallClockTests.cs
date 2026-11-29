using EduTracking.Domain.Common;

namespace EduTracking.UnitTests;

public class WallClockTests
{
    // Europe/London springs forward at 01:00 on 29 March 2026 (01:00-01:59 does not exist).
    private readonly WallClock london = new("Europe/London");

    [Fact]
    public void Converts_local_time_to_utc_with_daylight_saving()
    {
        Assert.Equal(new DateTime(2026, 1, 15, 10, 0, 0), london.ToUtc(new DateOnly(2026, 1, 15), new TimeOnly(10, 0)));
        Assert.Equal(new DateTime(2026, 6, 15, 9, 0, 0), london.ToUtc(new DateOnly(2026, 6, 15), new TimeOnly(10, 0)));
    }

    [Fact]
    public void Round_trips_utc_back_to_local()
    {
        var (date, time) = london.ToLocal(new DateTime(2026, 6, 15, 9, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 6, 15), date);
        Assert.Equal(new TimeOnly(10, 0), time);
    }

    [Fact]
    public void Skipped_spring_forward_hour_does_not_exist()
    {
        var day = new DateOnly(2026, 3, 29);
        Assert.False(london.Exists(day, new TimeOnly(1, 30)));
        Assert.True(london.Exists(day, new TimeOnly(2, 30)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Not/AZone")]
    public void Unknown_zone_falls_back_to_utc(string? zoneId)
    {
        var clock = new WallClock(zoneId);
        Assert.Equal(TimeZoneInfo.Utc.Id, clock.ZoneName);
        Assert.Equal(new DateTime(2026, 6, 15, 10, 0, 0), clock.ToUtc(new DateOnly(2026, 6, 15), new TimeOnly(10, 0)));
    }
}
