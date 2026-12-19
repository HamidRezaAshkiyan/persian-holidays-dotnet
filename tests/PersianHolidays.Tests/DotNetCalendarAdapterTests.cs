using Xunit;

namespace PersianHolidays.Tests;

public sealed class DotNetCalendarAdapterTests
{
    [Theory]
    [InlineData(1402, 29)]
    [InlineData(1403, 30)]
    [InlineData(0, 30)]
    public void EsfandLengthRespectsLeapYearsAndYearlessQueries(int year, int days)
    {
        var adapter = new DotNetCalendarAdapter();

        Assert.Equal(days, adapter.MonthLength(CalendarType.Jalali, year, 12));
    }
}
