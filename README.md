# PersianHolidays for .NET

A C# port of [karfekr/persian-holidays](https://github.com/karfekr/persian-holidays)
at commit `e93bb3e7bb75f76260506e6bcbacc2024dee9f11`. The library targets .NET 10
and embeds 645 bilingual events from the upstream MIT-licensed dataset.

Run `dotnet build PersianHolidays.csproj`, or reference the project from an
existing .NET application.

```csharp
using PersianHolidays;

var holidays = new HolidayCalendar(new DotNetCalendarAdapter());
var nowruz = holidays.GetEvents(CalendarType.Jalali, 1, 1);
var may2026 = holidays.GetMonthEvents(
    CalendarType.Gregorian, 5, new QueryOptions(Year: 2026));
var religiousEvents = holidays.GetYearEvents(
    CalendarType.Hijri, 1447, new QueryOptions(Categories: new[] { "religious" }));
```

Dates and years use the selected calendar. Categories use the upstream string
values and match any selected category. Setting `TrueHolidays: false` clears
the holiday flag on each result. Results follow upstream data order.

Yearless queries omit weekday-based rules and Easter. With a year, weekday
rules use the query's adapter or the calendar instance's default adapter.
The built-in adapter uses .NET's Persian, Gregorian, and arithmetic Hijri
calendars. Supply an `ICalendarAdapter` to match another calendar implementation,
such as a local Hijri calendar based on observed moon sightings. Adapters return
weekdays from Sunday (0) through Saturday (6). A year of 0 requests the maximum
possible month length for a yearless query.
