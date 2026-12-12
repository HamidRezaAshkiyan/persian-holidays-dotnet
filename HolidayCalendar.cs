using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;

namespace PersianHolidays;

public enum CalendarType { Jalali, Gregorian, Hijri }

public readonly record struct MonthDay(int Month, int Day);
public sealed record BilingualTitle(string Fa, string En);
public sealed record HolidayEvent(
    string Id, BilingualTitle Title, IReadOnlyList<string> Categories,
    bool IsHolidayInIran, CalendarType Calendar, string Type, MonthDay Date);

public sealed record QueryOptions(
    IReadOnlyCollection<string>? Categories = null, int? Year = null,
    ICalendarAdapter? Adapter = null, bool TrueHolidays = true);

public interface ICalendarAdapter
{
    // Sunday = 0, Saturday = 6.
    int FirstWeekdayOfMonth(CalendarType calendar, int year, int month);
    int MonthLength(CalendarType calendar, int year, int month);
}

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

public sealed class HolidayCalendar
{
    private static readonly ConcurrentDictionary<CalendarType, RawEvent[]> Data = new();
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
        foreach (RawEvent entry in Data.GetOrAdd(calendar, Load))
        {
            if (seen.Contains(entry.Id) ||
                (options?.Categories is { Count: > 0 } categories &&
                 !entry.Categories.Any(category => categories.Contains(category, StringComparer.Ordinal))))
                continue;

            bool spansDates = entry.Rule?.DurationDays is not null;
            IEnumerable<MonthDay> dates = entry.Rule is { } rule
                ? ResolveRule(rule, calendar, year, adapter)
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

    private static IEnumerable<MonthDay> ResolveRule(
        RelativeRule rule, CalendarType calendar, int? year, ICalendarAdapter? adapter)
    {
        return rule.Base == "fixed-date" || rule.DurationDays.HasValue
            ? ResolveDateRange(rule, calendar, year, adapter)
            : ResolveSingleRule(rule, calendar, year, adapter);
    }

    private static IEnumerable<MonthDay> ResolveDateRange(
        RelativeRule rule, CalendarType calendar, int? year, ICalendarAdapter? adapter)
    {
        if (rule.DurationDays is not (>= 1 and <= 366) || rule.OffsetDays is < 0 or > 366)
            throw new InvalidDataException("A date range requires a duration of 1–366 days and an offset of 0–366 days.");
        if (rule.Base is not ("fixed-date" or "nth-weekday-of-month"))
            throw new InvalidDataException($"Rule '{rule.Base}' does not support a date range.");
        if (rule.Base == "nth-weekday-of-month" && year is null)
            return Array.Empty<MonthDay>();

        int endOffset = rule.OffsetDays + rule.DurationDays.Value - 1;
        // Even the shortest supported calendar year has at least 354 days.
        int priorYears = year.HasValue ? (endOffset + 353) / 354 : 0;
        var dates = new HashSet<MonthDay>();
        for (int previous = 0; previous <= priorYears; previous++)
        {
            int? currentYear = year - previous;
            if (currentYear is <= 0)
                break;

            var anchor = rule.Base == "fixed-date"
                ? new MonthDay(rule.Month, rule.Day)
                : Weekday(rule, calendar, currentYear!.Value, adapter);
            int month = anchor.Month;
            int day = anchor.Day;
            var (days, variable) = RangeMonthLength(calendar, currentYear, month, adapter);

            for (int offset = 0; offset <= endOffset && day <= days; offset++)
            {
                if (currentYear == year && offset >= rule.OffsetDays)
                    dates.Add(new(month, day));

                if (offset == endOffset || day == days && variable)
                    break;

                if (day < days)
                {
                    day++;
                    continue;
                }

                day = 1;
                month = month % 12 + 1;
                if (month == 1)
                    currentYear++;
                if (currentYear > year)
                    break;
                (days, variable) = RangeMonthLength(calendar, currentYear, month, adapter);
            }
        }

        return dates.OrderBy(date => date.Month).ThenBy(date => date.Day);
    }

    private static (int Days, bool Variable) RangeMonthLength(
        CalendarType calendar, int? year, int month, ICalendarAdapter? adapter)
    {
        if (year.HasValue && adapter is not null)
            return (adapter.MonthLength(calendar, year.Value, month), false);

        return calendar switch
        {
            CalendarType.Gregorian when year.HasValue => (DateTime.DaysInMonth(year.Value, month), false),
            CalendarType.Gregorian => (DateTime.DaysInMonth(2001, month), month == 2),
            CalendarType.Jalali when month == 12 => (29, true),
            CalendarType.Jalali => (month <= 6 ? 31 : 30, false),
            CalendarType.Hijri => (29, true),
            _ => throw new ArgumentOutOfRangeException(nameof(calendar))
        };
    }

    private static IEnumerable<MonthDay> ResolveSingleRule(
        RelativeRule rule, CalendarType calendar, int? year, ICalendarAdapter? adapter)
    {
        switch (rule.Base)
        {
            case "day-candidates":
                foreach (int candidate in rule.Candidates ?? throw new InvalidDataException("Missing day candidates."))
                    yield return new(rule.Month, candidate);
                break;
            case "computus":
                if (year is int easterYear)
                    yield return Easter(easterYear, rule.OffsetDays);
                break;
            case "nth-weekday-of-month":
            case "month-weekday":
            case "month-end":
                if (year is int weekdayYear)
                    yield return Weekday(rule, calendar, weekdayYear, adapter);
                break;
            default:
                throw new InvalidDataException($"Unknown relative rule '{rule.Base}'.");
        }
    }

    private static MonthDay Weekday(
        RelativeRule rule, CalendarType calendar, int year, ICalendarAdapter? adapter)
    {
        if (adapter is null)
            throw new InvalidOperationException($"Rule '{rule.Base}' requires a calendar adapter.");

        int firstWeekday = adapter.FirstWeekdayOfMonth(calendar, year, rule.Month);
        int days = adapter.MonthLength(calendar, year, rule.Month);
        int firstMatch = 1 + (rule.Weekday - firstWeekday + 7) % 7;
        int day = (rule.Base == "month-end" ? "last" : rule.Occurrence) switch
        {
            "last" => firstMatch + 7 * ((days - firstMatch) / 7),
            "second" => firstMatch + 7,
            "third" => firstMatch + 14,
            "fourth" => firstMatch + 21,
            _ => firstMatch
        };
        if (day > days)
            throw new InvalidOperationException($"Rule '{rule.Base}' has no matching weekday occurrence.");
        return new(rule.Month, day);
    }

    private static MonthDay Easter(int year, int offset)
    {
        int goldenNumber = year % 19;
        int century = year / 100;
        int yearWithinCentury = year % 100;
        int lunarCorrection = (century - (century + 8) / 25 + 1) / 3;
        int epact = (19 * goldenNumber + century - century / 4 - lunarCorrection + 15) % 30;
        int weekdayCorrection =
            (32 + 2 * (century % 4) + 2 * (yearWithinCentury / 4) - epact - yearWithinCentury % 4) % 7;
        int leapCorrection = (goldenNumber + 11 * epact + 22 * weekdayCorrection) / 451;
        int result = epact + weekdayCorrection - 7 * leapCorrection + 114;
        return new(result / 31, result % 31 + 1 + offset);
    }

    private static RawEvent[] Load(CalendarType calendar)
    {
        if (!Enum.IsDefined(calendar))
            throw new ArgumentOutOfRangeException(nameof(calendar));

        string resource = $"PersianHolidays.Data.{calendar.ToString().ToLowerInvariant()}.json";
        using Stream stream = typeof(HolidayCalendar).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Missing event data for {calendar}.");
        return JsonSerializer.Deserialize<RawEvent[]>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException($"Invalid event data for {calendar}.");
    }

    private sealed record RawEvent(
        string Id, string Type, int Month, int Day, RelativeRule? Rule,
        BilingualTitle Title, string[] Categories, bool IsHolidayInIran);

    private sealed record RelativeRule(
        string Base, int Month, int Weekday, string? Occurrence, int OffsetDays, int[]? Candidates,
        int Day, int? DurationDays);
}
