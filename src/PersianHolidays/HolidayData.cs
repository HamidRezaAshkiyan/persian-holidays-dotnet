using System.Collections.Concurrent;
using System.Text.Json;

namespace PersianHolidays;

internal static class HolidayData
{
    private static readonly ConcurrentDictionary<CalendarType, RawEvent[]> Data = new();

    internal static RawEvent[] GetEvents(CalendarType calendar) => Data.GetOrAdd(calendar, Load);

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
}
