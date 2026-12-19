using System.Globalization;

namespace PersianHolidays;

public sealed class DotNetCalendarAdapter : ICalendarAdapter
{
    public int FirstWeekdayOfMonth(CalendarType calendar, int year, int month) =>
        (int)GetCalendar(calendar).ToDateTime(year, month, 1, 0, 0, 0, 0).DayOfWeek;

    public int MonthLength(CalendarType calendar, int year, int month)
    {
        Calendar systemCalendar = GetCalendar(calendar);
        if (year != 0)
            return systemCalendar.GetDaysInMonth(year, month);

        // A yearless query includes events on any potentially valid day.
        return calendar switch
        {
            CalendarType.Gregorian => DateTime.DaysInMonth(2000, month),
            CalendarType.Jalali => month is >= 1 and <= 6 ? 31 : 30,
            CalendarType.Hijri => 30,
            _ => throw new ArgumentOutOfRangeException(nameof(calendar))
        };
    }

    private static Calendar GetCalendar(CalendarType calendar) => calendar switch
    {
        CalendarType.Jalali => new PersianCalendar(),
        CalendarType.Gregorian => new GregorianCalendar(),
        CalendarType.Hijri => new HijriCalendar { HijriAdjustment = 0 },
        _ => throw new ArgumentOutOfRangeException(nameof(calendar))
    };
}
