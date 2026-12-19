namespace PersianHolidays;

public interface ICalendarAdapter
{
    // Sunday = 0, Saturday = 6.
    int FirstWeekdayOfMonth(CalendarType calendar, int year, int month);
    int MonthLength(CalendarType calendar, int year, int month);
}
