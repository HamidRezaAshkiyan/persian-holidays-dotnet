namespace PersianHolidays;

public readonly record struct MonthDay(int Month, int Day)
{
    internal int CompareTo(MonthDay other) =>
        (Month, Day).CompareTo((other.Month, other.Day));
}
