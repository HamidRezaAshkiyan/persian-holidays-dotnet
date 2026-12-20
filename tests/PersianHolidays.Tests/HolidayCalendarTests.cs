using Xunit;

namespace PersianHolidays.Tests;

public sealed class HolidayCalendarTests
{
    private readonly HolidayCalendar calendar = new(new DotNetCalendarAdapter());

    [Theory]
    [InlineData(12, 25, "gregorian-12-25-biljnu")]
    [InlineData(10, 31, "gregorian-10-31-1cfx8v5")]
    public void FixedDateLookupWithAYearSkipsUnrelatedWeekdayRules(int month, int day, string id)
    {
        var withoutAdapter = new HolidayCalendar();

        Assert.Contains(withoutAdapter.GetEvents(CalendarType.Gregorian, month, day,
            new QueryOptions(Year: 2026)), e => e.Id == id);
    }

    [Fact]
    public void WeekdayLookupStillRequiresAnAdapterWhenARuleCanMatch()
    {
        var withoutAdapter = new HolidayCalendar();

        Assert.Throws<InvalidOperationException>(() => withoutAdapter.GetEvents(
            CalendarType.Gregorian, 5, 10, new QueryOptions(Year: 2026)));
        Assert.Contains(calendar.GetEvents(CalendarType.Gregorian, 5, 10, new QueryOptions(Year: 2026)),
            e => e.Id == "gregorian-mothers-day");
    }

    [Fact]
    public void HijriLookupsUseOnlyTheRequestedYearForWithinYearRanges()
    {
        var singleYearCalendar = new HolidayCalendar(new SingleYearAdapter(1447));

        Assert.Contains(singleYearCalendar.GetEvents(CalendarType.Hijri, 10, 1, new QueryOptions(Year: 1447)),
            e => e.Id == "hijri-10-01-hum8ft");
        Assert.Equal(3, singleYearCalendar.GetYearEvents(CalendarType.Hijri, 1447)
            .Count(e => e.Id == "hijri-12-11-557yvv"));
    }

    [Fact]
    public void NowruzHasBilingualTitlesAndIsAPublicHoliday()
    {
        var holiday = Assert.Single(calendar.GetEvents(CalendarType.Jalali, 1, 1),
            e => e.Id == "jalali-01-01-3imwl2");

        Assert.Equal("نوروز", holiday.Title.Fa);
        Assert.Equal("Nowruz (Persian New Year)", holiday.Title.En);
        Assert.Equal(new MonthDay(1, 1), holiday.Date);
        Assert.True(holiday.IsHolidayInIran);
    }

    [Fact]
    public void HijriCategoryFilterAndHolidayFlagAreIndependent()
    {
        var options = new QueryOptions(Categories: new[] { "religious" }, TrueHolidays: false);
        var events = calendar.GetEvents(CalendarType.Hijri, 10, 1, options);
        var holiday = Assert.Single(events, e => e.Id == "hijri-10-01-hum8ft");

        Assert.Equal("Eid al-Fitr", holiday.Title.En);
        Assert.False(holiday.IsHolidayInIran);
        Assert.All(events, e => Assert.Contains("religious", e.Categories));
        Assert.DoesNotContain(calendar.GetEvents(CalendarType.Hijri, 10, 1,
            new QueryOptions(Categories: new[] { "ancient" })), e => e.Id == holiday.Id);
    }

    [Fact]
    public void EasterUsesTheQueryYearAndIsOmittedWithoutOne()
    {
        const string id = "gregorian-easter";

        Assert.DoesNotContain(calendar.GetMonthEvents(CalendarType.Gregorian, 4), e => e.Id == id);
        var easter = Assert.Single(calendar.GetMonthEvents(CalendarType.Gregorian, 4,
            new QueryOptions(Year: 2026)), e => e.Id == id);

        Assert.Equal(new MonthDay(4, 5), easter.Date);
    }

    [Fact]
    public void MultiDayObservanceReturnsOneEntryPerDateAcrossMonths()
    {
        const string id = "gregorian-11-25-e059d9c8";
        var events = calendar.GetYearEvents(CalendarType.Gregorian, 2026).Where(e => e.Id == id);
        var expected = Enumerable.Range(25, 6).Select(day => new MonthDay(11, day))
            .Concat(Enumerable.Range(1, 10).Select(day => new MonthDay(12, day)));

        Assert.Equal(expected, events.Select(e => e.Date));
    }

    private sealed class SingleYearAdapter(int supportedYear) : ICalendarAdapter
    {
        private readonly DotNetCalendarAdapter adapter = new();

        public int FirstWeekdayOfMonth(CalendarType calendar, int year, int month) =>
            adapter.FirstWeekdayOfMonth(calendar, CheckYear(year), month);

        public int MonthLength(CalendarType calendar, int year, int month) =>
            adapter.MonthLength(calendar, CheckYear(year), month);

        private int CheckYear(int year) => year == supportedYear
            ? year
            : throw new ArgumentOutOfRangeException(nameof(year), year, "No calendar data for this year.");
    }
}
