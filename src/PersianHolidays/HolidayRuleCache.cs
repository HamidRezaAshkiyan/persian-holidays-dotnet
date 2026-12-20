using System.Runtime.CompilerServices;

namespace PersianHolidays;

internal sealed class HolidayRuleCache
{
    private const int MaxEntries = 256;
    private static readonly ConditionalWeakTable<DotNetCalendarAdapter, HolidayRuleCache> Caches = new();

    private readonly Dictionary<(RelativeRule Rule, CalendarType Calendar, int Year), MonthDay[]> entries = new();
    private readonly Queue<(RelativeRule Rule, CalendarType Calendar, int Year)> insertionOrder = new();

    internal static MonthDay[] GetOrAdd(
        DotNetCalendarAdapter adapter, RelativeRule rule, CalendarType calendar, int year, Func<MonthDay[]> resolve)
    {
        var cache = Caches.GetValue(adapter, _ => new HolidayRuleCache());
        var key = (rule, calendar, year);
        lock (cache.entries)
        {
            if (cache.entries.TryGetValue(key, out var dates))
                return dates;

            dates = resolve();
            if (cache.entries.Count == MaxEntries)
                cache.entries.Remove(cache.insertionOrder.Dequeue());

            cache.entries.Add(key, dates);
            cache.insertionOrder.Enqueue(key);
            return dates;
        }
    }
}
