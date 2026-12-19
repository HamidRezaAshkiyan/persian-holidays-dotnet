namespace PersianHolidays;

internal sealed record RawEvent(
    string Id, string Type, int Month, int Day, RelativeRule? Rule,
    BilingualTitle Title, string[] Categories, bool IsHolidayInIran);
