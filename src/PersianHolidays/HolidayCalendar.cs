namespace PersianHolidays;

public sealed class HolidayCalendar
{
    private readonly ICalendarAdapter? defaultAdapter;

    public HolidayCalendar(ICalendarAdapter? adapter = null) => defaultAdapter = adapter;

    public IReadOnlyList<HolidayEvent> GetEvents(
        CalendarType calendar, int month, int day, QueryOptions? options = null)
    {
        var date = new MonthDay(month, day);
        return Query(calendar, options?.Year, options, options?.Adapter ?? defaultAdapter, date, date);
    }

    public IReadOnlyList<HolidayEvent> GetMonthEvents(
        CalendarType calendar, int month, QueryOptions? options = null)
    {
        var adapter = options?.Adapter ?? defaultAdapter;
        int lastDay = adapter?.MonthLength(calendar, options?.Year ?? 0, month) ?? 31;
        return Query(calendar, options?.Year, options, adapter, new(month, 1), new(month, lastDay));
    }

    public IReadOnlyList<HolidayEvent> GetYearEvents(
        CalendarType calendar, int year, QueryOptions? options = null)
    {
        var adapter = options?.Adapter ?? defaultAdapter;
        int lastDay = adapter?.MonthLength(calendar, year, 12) ?? 31;
        return Query(calendar, year, options, adapter, new(1, 1), new(12, lastDay));
    }

    private static IReadOnlyList<HolidayEvent> Query(
        CalendarType calendar, int? year, QueryOptions? options,
        ICalendarAdapter? adapter, MonthDay start, MonthDay end)
    {
        var events = new List<HolidayEvent>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (RawEvent entry in HolidayData.GetEvents(calendar))
        {
            if (seen.Contains(entry.Id) ||
                (options?.Categories is { Count: > 0 } categories &&
                 !entry.Categories.Any(category => categories.Contains(category, StringComparer.Ordinal))))
                continue;

            bool spansDates = entry.Rule?.DurationDays is not null;
            IEnumerable<MonthDay> dates = entry.Rule is { } rule
                ? HolidayRuleResolver.Resolve(rule, calendar, year, adapter)
                : new[] { new MonthDay(entry.Month, entry.Day) };

            foreach (MonthDay date in dates)
            {
                if (Compare(date, start) < 0 || Compare(date, end) > 0)
                    continue;

                seen.Add(entry.Id);
                events.Add(new(entry.Id, entry.Title, Array.AsReadOnly(entry.Categories),
                    entry.IsHolidayInIran && (options?.TrueHolidays ?? true),
                    calendar, entry.Type, date));
                if (!spansDates)
                    break;
            }
        }

        return events.AsReadOnly();
    }

    private static int Compare(MonthDay left, MonthDay right) =>
        (left.Month, left.Day).CompareTo((right.Month, right.Day));
}
