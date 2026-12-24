# PersianHolidays for .NET

**PersianHolidays** is a .NET library for looking up holidays and observances in the Jalali (Persian), Gregorian, and Hijri calendars. It embeds event definitions with Persian and English titles, categories, and a flag for Iranian public holidays. The data ships with the library, so lookups work offline.

## Install

In a project targeting .NET 10, install [PersianHolidays from NuGet](https://www.nuget.org/packages/PersianHolidays):

```sh
dotnet add package PersianHolidays
```

## Quick start

```csharp
using System;
using PersianHolidays;

var calendar = new HolidayCalendar(new DotNetCalendarAdapter());

// Farvardin 1 in the Jalali calendar: Nowruz.
var events = calendar.GetEvents(CalendarType.Jalali, month: 1, day: 1);

foreach (var holiday in events)
{
    Console.WriteLine($"{holiday.Title.Fa} / {holiday.Title.En}");
    Console.WriteLine($"Public holiday in Iran: {holiday.IsHolidayInIran}");
}
```

### Look up a month or year

```csharp
// May 2026 in the Gregorian calendar, including rules that depend on the year.
var may = calendar.GetMonthEvents(
    CalendarType.Gregorian, month: 5, options: new QueryOptions(Year: 2026));

// Religious observances in Hijri year 1447.
var religious = calendar.GetYearEvents(
    CalendarType.Hijri, year: 1447,
    options: new QueryOptions(Categories: new[] { "religious" }));
```

- Dates and years are in the calendar you select. The library looks up events; it does not convert query dates between calendars.
- Results include observances as well as holidays. Check `IsHolidayInIran` to distinguish them. `TrueHolidays: false` clears the flag; it does not filter records out.
- Categories match any of the requested upstream values and are case-sensitive.
- Without a year, weekday-based rules and Easter are omitted. A query with a year requires an adapter if a weekday-based rule could fall within its dates. The built-in `DotNetCalendarAdapter` uses arithmetic Hijri dates. Supply an `ICalendarAdapter` if you need a different convention.
- With a year and an adapter, lookups use that adapter's month lengths to exclude dates such as day 30 in a 29-day Hijri month.
- Multi-day events can produce one result per matching date with the same event ID. When a month boundary cannot be determined from the year or adapter, a multi-day result can stop at that boundary.

## Business-day calculations

Version 2.5.0 supports the business-day operations from [upstream 2.5.0](https://github.com/karfekr/persian-holidays/tree/2.5.0). When converting a timestamp, use `DateOnly.FromDateTime(timestamp.UtcDateTime)` with a `DateTimeOffset` to match upstream UTC dates.

Use the optional `BusinessDayCalendar` API from the same NuGet package. It
checks public holidays in all three embedded calendars, not every observance.

```csharp
var businessDays = new BusinessDayCalendar(
    weekendDays: new[] { DayOfWeek.Friday, DayOfWeek.Saturday },
    dateOverrides: new Dictionary<DateOnly, bool>
    {
        [new(2026, 12, 26)] = true,  // exceptional working Saturday
        [new(2026, 12, 27)] = false  // exceptional closure
    });

var next = businessDays.NextBusinessDay(new DateOnly(2026, 12, 24));
var deadline = businessDays.AddBusinessDays(new DateOnly(2026, 12, 24), 3);
var previous = businessDays.AddBusinessDays(deadline, -1);
bool working = businessDays.IsBusinessDay(deadline);
```

- Dates are Gregorian `DateOnly` values. Friday is the default weekend;
  pass an empty weekday collection to disable weekends. All seven weekdays
  cannot be weekends.
- Date overrides take precedence over weekends and public holidays:
  `true` means working and `false` means closed. Configuration is copied
  at construction.
- `NextBusinessDay` is strictly after the input. `AddBusinessDays` excludes
  the starting date, moves forwards for positive offsets and backwards for
  negative offsets. Zero returns the input unchanged, even if it is closed.
- The API uses the built-in .NET Persian calendar and arithmetic Hijri calendar
  (adjustment 0). Calendar-based checks require a date supported by those
  calendars. Actual lunar dates and exceptional closures may differ from
  the calculated data; use overrides when needed. Out-of-range calculations throw.

## Credits and license

The .NET port and NuGet package were created by [Hamid Reza Ashkiyan](https://github.com/HamidRezaAshkiyan). The original engine and event dataset are from [Karfekr’s persian-holidays project](https://github.com/karfekr/persian-holidays). This port embeds JSON assets from the [upstream releases](https://github.com/karfekr/persian-holidays/releases). See the [MIT license](https://github.com/HamidRezaAshkiyan/persian-holidays-dotnet/blob/main/LICENSE).

Upstream 2.0.0 consolidated several multi-day observances. For example, all four days of Nowruz now share the first day's event ID instead of having separate IDs. If you store event IDs, review this change before upgrading.

## Build from source

Run `dotnet build PersianHolidays.csproj` at the repository root. Library source lives in `src/PersianHolidays/`.

## Update holiday data

From the repository root, run `python3 scripts/sync-holidays.py`. The script
downloads assets only when their upstream digest changes or the local copy
needs verification. It verifies each download against the upstream SHA-256
before writing readable, two-space-indented UTF-8 JSON with LF line endings.
That keeps Git diffs focused on event changes rather than upstream formatting.

Commit `scripts/holiday-data-lock.json` with the data updates. It records both
the upstream asset hash and the hash of the formatted local copy so repeat runs
can skip downloads without mixing up the two byte formats.

Use `python3 scripts/sync-holidays.py --check` to check without writing.
It exits with 0 when all files match the recorded hashes, 1 when data needs
updating or verification, and 2 if the check fails. After updating, review the
data diff and run the tests.

## Run the tests

```sh
dotnet test tests/PersianHolidays.Tests/PersianHolidays.Tests.csproj
python3 -m unittest discover -s scripts/tests
```

GitHub Actions runs the same test project for pull requests and pushes to `main`.

## Publishing to NuGet

Run **NuGet release** from the repository's **Actions** tab and enter a package
version. The workflow uploads the built `.nupkg` as an artifact.

To publish, configure a [NuGet.org Trusted Publishing policy](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing)
for `HamidRezaAshkiyan/persian-holidays-dotnet` and workflow file `nuget.yml`.
Leave the environment blank and scope the policy to `PersianHolidays`. The policy
must allow pushing new packages for the first release. No `NUGET_API_KEY`
repository secret is required.

Run the workflow on `main` with **Publish to NuGet.org** enabled and an unused
package version. Leave publishing disabled to build and download the artifact
without releasing it.
