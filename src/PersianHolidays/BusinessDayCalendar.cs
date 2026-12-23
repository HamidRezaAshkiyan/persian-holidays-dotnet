using System.Globalization;

namespace PersianHolidays;

/// <summary>Calculates Iranian business days using the embedded public holiday data.</summary>
public sealed class BusinessDayCalendar
{
    private readonly HashSet<DayOfWeek> weekendDays;
    private readonly Dictionary<DateOnly, bool> dateOverrides;
    private readonly HolidayCalendar holidays = new(new DotNetCalendarAdapter());

    /// <param name="weekendDays">Weekdays that are closed. Defaults to Friday only.</param>
    /// <param name="dateOverrides">Gregorian dates mapped to true (working) or false (closed).
    /// Overrides take precedence over both weekends and holidays.</param>
    public BusinessDayCalendar(
        IEnumerable<DayOfWeek>? weekendDays = null,
        IReadOnlyDictionary<DateOnly, bool>? dateOverrides = null)
    {
        this.weekendDays = new HashSet<DayOfWeek>(weekendDays ?? new[] { DayOfWeek.Friday });
        if (this.weekendDays.Any(day => (int)day is < 0 or > 6) || this.weekendDays.Count == 7)
            throw new ArgumentException("Weekend days must be valid weekdays and leave at least one working weekday.",
                nameof(weekendDays));

        this.dateOverrides = dateOverrides is null ? new() : new(dateOverrides);
    }

    /// <summary>Returns whether the Gregorian date is a working day.</summary>
    public bool IsBusinessDay(DateOnly date)
    {
        if (dateOverrides.TryGetValue(date, out bool working))
            return working;
        if (weekendDays.Contains(date.DayOfWeek))
            return false;

        DateTime value = date.ToDateTime(TimeOnly.MinValue);
        return !IsPublicHoliday(CalendarType.Gregorian, new GregorianCalendar(), value)
            && !IsPublicHoliday(CalendarType.Jalali, new PersianCalendar(), value)
            && !IsPublicHoliday(CalendarType.Hijri, new HijriCalendar { HijriAdjustment = 0 }, value);
    }

    /// <summary>Returns the first business day strictly after the supplied date.</summary>
    public DateOnly NextBusinessDay(DateOnly date) => AddBusinessDays(date, 1);

    /// <summary>Moves by the specified number of business days, excluding the starting date.
    /// Negative offsets move backwards; zero returns the original date unchanged.</summary>
    public DateOnly AddBusinessDays(DateOnly date, int days)
    {
        int direction = Math.Sign(days);
        while (days != 0)
        {
            date = date.AddDays(direction);
            if (IsBusinessDay(date))
                days -= direction;
        }

        return date;
    }

    private bool IsPublicHoliday(CalendarType calendar, Calendar systemCalendar, DateTime date) =>
        holidays.GetEvents(calendar, systemCalendar.GetMonth(date), systemCalendar.GetDayOfMonth(date),
            new QueryOptions(Year: systemCalendar.GetYear(date))).Any(e => e.IsHolidayInIran);
}
