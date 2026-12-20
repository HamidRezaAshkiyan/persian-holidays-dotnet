namespace PersianHolidays;

internal static class HolidayRuleResolver
{
    internal static IEnumerable<MonthDay> Resolve(
        RelativeRule rule, CalendarType calendar, int? year, ICalendarAdapter? adapter)
    {
        MonthDay[] ResolveCore() => (rule.Base == "fixed-date" ||
            (IsWeekdayRule(rule) && (rule.DurationDays.HasValue || rule.OffsetDays != 0))
            ? ResolveDateRange(rule, calendar, year, adapter)
            : ResolveSingleRule(rule, calendar, year, adapter)).ToArray();

        // Custom adapters can expose changing calendar data. Only cache the stable built-in one.
        return adapter is DotNetCalendarAdapter builtIn && year is int y
            ? HolidayRuleCache.GetOrAdd(builtIn, rule, calendar, y, ResolveCore)
            : ResolveCore();
    }

    private static bool IsWeekdayRule(RelativeRule rule) =>
        rule.Base is "nth-weekday-of-month" or "month-weekday" or "month-end";

    private static IEnumerable<MonthDay> ResolveDateRange(
        RelativeRule rule, CalendarType calendar, int? year, ICalendarAdapter? adapter)
    {
        if (rule.Base == "fixed-date" && rule.DurationDays is null)
            throw new InvalidDataException("A fixed-date range requires a duration.");
        int duration = rule.DurationDays ?? 1;
        if (duration is < 1 or > 366 || rule.OffsetDays is < 0 or > 366)
            throw new InvalidDataException("A date range requires a duration of 1–366 days and an offset of 0–366 days.");
        if (IsWeekdayRule(rule) && year is null)
            return Array.Empty<MonthDay>();

        int endOffset = rule.OffsetDays + duration - 1;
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
                if (rule.Month is < 1 or > 12 || rule.Candidates is not { Length: > 0 } candidates)
                    throw new InvalidDataException("A day-candidates rule requires a month and at least one candidate.");
                foreach (int candidate in candidates.Distinct())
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

        if (rule.Month is < 1 or > 12 || rule.Weekday is < 0 or > 6)
            throw new InvalidDataException($"Rule '{rule.Base}' has an invalid month or weekday.");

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
        var date = new DateOnly(year, result / 31, result % 31 + 1).AddDays(offset);
        return new(date.Month, date.Day);
    }
}
