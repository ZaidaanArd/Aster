using DynamicIsland.Services;
using Xunit;

namespace DynamicIsland.Tests;

public class PrayerTimesTests
{
    private const double JakartaLat = -6.2088;
    private const double JakartaLon = 106.8456;

    [Theory]
    [InlineData(2026, 1, 15)]
    [InlineData(2026, 4, 1)]
    [InlineData(2026, 7, 20)]
    [InlineData(2026, 12, 2)]
    public void DailyPrayers_AreInOrder(int year, int month, int day)
    {
        var times = PrayerTimesService.Compute(new DateTime(year, month, day), JakartaLat, JakartaLon, 7);

        Assert.Equal(new[] { "Subuh", "Dzuhur", "Ashar", "Maghrib", "Isya" }, times.Select(t => t.Name));
        for (var i = 1; i < times.Count; i++)
        {
            Assert.True(times[i].Time > times[i - 1].Time, $"{times[i].Name} should come after {times[i - 1].Name}");
        }
    }

    [Theory]
    [InlineData(2026, 2, 11)]
    [InlineData(2026, 5, 14)]
    [InlineData(2026, 11, 3)]
    public void Dzuhur_StaysNearSolarNoon_InJakarta(int year, int month, int day)
    {
        // Jakarta's solar transit moves between roughly 11:39 and 12:10 WIB over the year (+2 min ihtiyat).
        var dzuhur = PrayerTimesService.Compute(new DateTime(year, month, day), JakartaLat, JakartaLon, 7)
            .Single(t => t.Name == "Dzuhur").Time;

        Assert.InRange(dzuhur.TimeOfDay, new TimeSpan(11, 35, 0), new TimeSpan(12, 15, 0));
    }

    [Fact]
    public void Jakarta_2Dec2026_MatchesKemenagSchedule()
    {
        // Published Kemenag RI schedule for Jakarta, early December (minutes), tolerance ±3 min.
        var expected = new Dictionary<string, TimeSpan>
        {
            ["Subuh"] = new(4, 4, 0),
            ["Dzuhur"] = new(11, 43, 0),
            ["Ashar"] = new(15, 9, 0),
            ["Maghrib"] = new(17, 57, 0),
            ["Isya"] = new(19, 12, 0)
        };

        var times = PrayerTimesService.Compute(new DateTime(2026, 12, 2), JakartaLat, JakartaLon, 7);
        foreach (var prayer in times)
        {
            var difference = Math.Abs((prayer.Time.TimeOfDay - expected[prayer.Name]).TotalMinutes);
            Assert.True(difference <= 3, $"{prayer.Name} was {prayer.Time:HH:mm}, expected about {expected[prayer.Name]:hh\\:mm}");
        }
    }

    [Fact]
    public void Semarang_IsEarlierThanJakarta_BecauseItIsFurtherEast()
    {
        var date = new DateTime(2026, 12, 2);
        var jakarta = PrayerTimesService.Compute(date, JakartaLat, JakartaLon, 7).Single(t => t.Name == "Dzuhur").Time;
        var semarang = PrayerTimesService.Compute(date, -6.9932, 110.4203, 7).Single(t => t.Name == "Dzuhur").Time;

        // ~3.6° further east ≈ 14 minutes earlier transit.
        var minutes = (jakarta - semarang).TotalMinutes;
        Assert.InRange(minutes, 12, 16);
    }
}
