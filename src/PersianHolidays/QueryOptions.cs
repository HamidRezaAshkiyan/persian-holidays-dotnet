namespace PersianHolidays;

public sealed record QueryOptions(
    IReadOnlyCollection<string>? Categories = null, int? Year = null,
    ICalendarAdapter? Adapter = null, bool TrueHolidays = true);
