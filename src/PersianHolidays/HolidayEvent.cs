namespace PersianHolidays;

public sealed record HolidayEvent(
    string Id, BilingualTitle Title, IReadOnlyList<string> Categories,
    bool IsHolidayInIran, CalendarType Calendar, string Type, MonthDay Date);
