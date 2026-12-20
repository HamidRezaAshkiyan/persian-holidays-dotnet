using System.Runtime.CompilerServices;

namespace PersianHolidays;

internal sealed class HolidayRuleCache
{
    private const int MaxEntries = 256;
    private static readonly ConditionalWeakTable<DotNetCalendarAdapter, HolidayRuleCache> Caches = new();

    private readonly Dictionary<CacheKey, MonthDay[]> entries = new();
    private readonly Queue<CacheKey> insertionOrder = new();

    internal static MonthDay[] GetOrAdd(
        DotNetCalendarAdapter adapter, RelativeRule rule, CalendarType calendar, int year,
        (int First, int Last) anchorOffsets, Func<MonthDay[]> resolve)
    {
        var cache = Caches.GetValue(adapter, _ => new HolidayRuleCache());
        var key = new CacheKey(rule, calendar, year, anchorOffsets);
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

    private readonly record struct CacheKey(
        RelativeRule Rule, CalendarType Calendar, int Year, (int First, int Last) AnchorOffsets);
}
