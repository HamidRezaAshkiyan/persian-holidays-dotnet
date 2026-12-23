using Xunit;

namespace PersianHolidays.Tests;

public sealed class BusinessDayCalendarTests
{
    private readonly BusinessDayCalendar calendar = new();

    [Fact]
    public void FridayIsClosedButNonPublicObservancesAreWorkingDays()
    {
        Assert.True(calendar.IsBusinessDay(new(2025, 12, 25))); // Christmas
        Assert.False(calendar.IsBusinessDay(new(2025, 12, 26))); // Friday
        Assert.True(calendar.IsBusinessDay(new(2025, 12, 27)));
        Assert.Equal(new DateOnly(2025, 12, 27), calendar.NextBusinessDay(new(2025, 12, 25)));
    }

    [Fact]
    public void SkipsJalaliAndHijriPublicHolidays()
    {
        for (int day = 21; day <= 24; day++)
            Assert.False(calendar.IsBusinessDay(new(2026, 3, day))); // Nowruz

        Assert.False(calendar.IsBusinessDay(new(2026, 5, 26))); // Eid al-Adha (arithmetic Hijri)
        Assert.Equal(new DateOnly(2026, 5, 27), calendar.NextBusinessDay(new(2026, 5, 25)));
        Assert.Equal(new DateOnly(2026, 3, 25), calendar.NextBusinessDay(new(2026, 3, 20)));
    }

    [Fact]
    public void CustomWeekendsCanIncludeSaturdayOrBeEmpty()
    {
        var twoDayWeekend = new BusinessDayCalendar(new[] { DayOfWeek.Friday, DayOfWeek.Saturday });
        Assert.Equal(new DateOnly(2025, 12, 28), twoDayWeekend.NextBusinessDay(new(2025, 12, 25)));
        Assert.True(new BusinessDayCalendar(Array.Empty<DayOfWeek>()).IsBusinessDay(new(2025, 12, 26)));
    }

    [Fact]
    public void DateOverridesTakePrecedenceAndAreCopied()
    {
        var overrides = new Dictionary<DateOnly, bool>
        {
            [new(2026, 3, 20)] = true,
            [new(2026, 3, 21)] = true,
            [new(2026, 3, 25)] = false
        };
        var custom = new BusinessDayCalendar(dateOverrides: overrides);
        overrides.Clear();

        Assert.True(custom.IsBusinessDay(new(2026, 3, 20))); // Friday and public holiday
        Assert.True(custom.IsBusinessDay(new(2026, 3, 21))); // Nowruz
        Assert.False(custom.IsBusinessDay(new(2026, 3, 25)));
        Assert.Equal(new DateOnly(2026, 3, 26), custom.NextBusinessDay(new(2026, 3, 21)));
    }

    [Fact]
    public void OffsetsExcludeStartAndCrossYearBoundaries()
    {
        Assert.Equal(new DateOnly(2027, 1, 3), calendar.AddBusinessDays(new(2026, 12, 31), 2));
        Assert.Equal(new DateOnly(2026, 12, 31), calendar.AddBusinessDays(new(2027, 1, 3), -2));
        Assert.Equal(new DateOnly(2027, 1, 1), calendar.AddBusinessDays(new(2027, 1, 1), 0));
        Assert.Equal(new DateOnly(2026, 3, 18), calendar.AddBusinessDays(new(2026, 3, 25), -1));
    }

    [Fact]
    public void InvalidWeekendConfigurationsAndOutOfRangeDatesThrow()
    {
        Assert.Throws<ArgumentException>(() => new BusinessDayCalendar(new[] { (DayOfWeek)7 }));
        Assert.Throws<ArgumentException>(() => new BusinessDayCalendar(Enum.GetValues<DayOfWeek>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => calendar.NextBusinessDay(DateOnly.MaxValue));
    }
}
