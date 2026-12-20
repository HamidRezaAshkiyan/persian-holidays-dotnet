using Xunit;

namespace PersianHolidays.Tests;

public sealed class HolidayRuleResolverTests
{
    [Fact]
    public void CrossYearRangeResolvesEachAnchorEvenAfterCachingAnotherLookup()
    {
        var adapter = new DotNetCalendarAdapter();
        var newYearsEve = new MonthDay(12, 31);
        var newYearsDay = new MonthDay(1, 1);
        var rule = new RelativeRule("fixed-date", 12, 0, null, 0, null, 31, 2);

        Assert.Equal(newYearsEve, Assert.Single(HolidayRuleResolver.Resolve(
            rule, CalendarType.Gregorian, 2026, adapter, newYearsEve, newYearsEve)));
        Assert.Equal(newYearsDay, Assert.Single(HolidayRuleResolver.Resolve(
            rule, CalendarType.Gregorian, 2026, adapter, newYearsDay, newYearsDay)));
        Assert.Equal(new[] { newYearsDay, newYearsEve }, HolidayRuleResolver.Resolve(
            rule, CalendarType.Gregorian, 2026, adapter, newYearsDay, newYearsEve));
    }
}
