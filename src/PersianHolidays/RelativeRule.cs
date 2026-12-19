namespace PersianHolidays;

internal sealed record RelativeRule(
    string Base, int Month, int Weekday, string? Occurrence, int OffsetDays, int[]? Candidates,
    int Day, int? DurationDays);
