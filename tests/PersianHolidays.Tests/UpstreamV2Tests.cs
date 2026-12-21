using Xunit;

namespace PersianHolidays.Tests;

public sealed class UpstreamV2Tests
{
    private readonly HolidayCalendar calendar = new(new DotNetCalendarAdapter());

    [Fact]
    public void MultipleAgencyFiltersReturnOneMatchingEvent()
    {
        var events = calendar.GetEvents(CalendarType.Gregorian, 6, 7,
            new QueryOptions(Categories: new[] { "food_and_agriculture_organization", "world_health_organization" }));

        var holiday = Assert.Single(events);
        Assert.Equal("World Food Safety Day", holiday.Title.En);
        Assert.Contains("food_and_agriculture_organization", holiday.Categories);
        Assert.Contains("world_health_organization", holiday.Categories);
    }

    [Fact]
    public void NowruzUsesOnePublicHolidayIdAcrossFourDays()
    {
        const string id = "jalali-01-01-3imwl2";
        var days = calendar.GetMonthEvents(CalendarType.Jalali, 1).Where(e => e.Id == id).ToArray();

        Assert.Equal(Enumerable.Range(1, 4).Select(day => new MonthDay(1, day)), days.Select(e => e.Date));
        Assert.All(days, e => Assert.True(e.IsHolidayInIran));
        Assert.DoesNotContain(calendar.GetMonthEvents(CalendarType.Jalali, 1),
            e => e.Id is "jalali-01-02-19ogomy" or "jalali-01-03-16fgpuk" or "jalali-01-04-136gr24");
    }

    [Fact]
    public void HijriDataIncludesSecondEidHolidayAndConsolidatedTashriq()
    {
        var eid = Assert.Single(calendar.GetEvents(CalendarType.Hijri, 10, 2),
            e => e.Id == "hijri-10-02-2shawwal");
        Assert.True(eid.IsHolidayInIran);

        var tashriq = calendar.GetMonthEvents(CalendarType.Hijri, 12, new QueryOptions(Year: 1447))
            .Where(e => e.Id == "hijri-12-11-557yvv");
        Assert.Equal(Enumerable.Range(11, 3).Select(day => new MonthDay(12, day)), tashriq.Select(e => e.Date));
    }

    [Fact]
    public void CorrectedObservanceIsNotAnIranianPublicHoliday()
    {
        var observance = Assert.Single(calendar.GetEvents(CalendarType.Jalali, 3, 23),
            e => e.Id == "jalali-03-23-piqu978");
        Assert.False(observance.IsHolidayInIran);
    }

    [Theory]
    [InlineData(0, 1, "month")]
    [InlineData(13, 1, "month")]
    [InlineData(1, 0, "day")]
    [InlineData(1, 32, "day")]
    public void DayLookupRejectsOutOfRangeDateParts(int month, int day, string parameter)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => calendar.GetEvents(CalendarType.Gregorian, month, day));
        Assert.Equal(parameter, error.ParamName);
    }

    [Fact]
    public void MonthLookupValidatesMonthAndWorksWithoutAnAdapterYear()
    {
        var strictCalendar = new HolidayCalendar(new YearRequiredAdapter());
        Assert.Throws<ArgumentOutOfRangeException>(
            () => strictCalendar.GetMonthEvents(CalendarType.Gregorian, 13));
        Assert.Contains(strictCalendar.GetMonthEvents(CalendarType.Jalali, 1),
            e => e.Id == "jalali-01-01-3imwl2");
    }

    [Fact]
    public void HijriDayThirtyRequiresAValidDateWhenTheYearIsKnown()
    {
        const string id = "hijri-02-30-8jkjp0";

        Assert.Contains(calendar.GetEvents(CalendarType.Hijri, 2, 30), e => e.Id == id);
        Assert.DoesNotContain(calendar.GetEvents(CalendarType.Hijri, 2, 30,
            new QueryOptions(Year: 1447)), e => e.Id == id);
    }

    [Theory]
    [InlineData(CalendarType.Jalali, 1405)]
    [InlineData(CalendarType.Gregorian, 2026)]
    [InlineData(CalendarType.Hijri, 1447)]
    public void MonthlyAndYearlyQueriesAgree(CalendarType type, int year)
    {
        static IEnumerable<(int Month, int Day, string Id)> Sort(IEnumerable<HolidayEvent> events) =>
            events.Select(e => (e.Date.Month, e.Date.Day, e.Id)).Order();

        var monthly = Enumerable.Range(1, 12)
            .SelectMany(month => calendar.GetMonthEvents(type, month, new QueryOptions(Year: year)));
        Assert.Equal(Sort(calendar.GetYearEvents(type, year)), Sort(monthly));
    }

    private sealed class YearRequiredAdapter : ICalendarAdapter
    {
        public int FirstWeekdayOfMonth(CalendarType calendar, int year, int month) =>
            throw new InvalidOperationException("The yearless query must not call the adapter.");

        public int MonthLength(CalendarType calendar, int year, int month) =>
            throw new InvalidOperationException("The yearless query must not call the adapter.");
    }
}
