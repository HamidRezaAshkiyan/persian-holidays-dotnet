# PersianHolidays for .NET

A C# port of [karfekr/persian-holidays](https://github.com/karfekr/persian-holidays)
synced through upstream [`38d3e78`](https://github.com/karfekr/persian-holidays/commit/38d3e78c0a46fa2d30a50670f1f16ff1c8d1b94a) (npm version 1.8.2).
The library targets .NET 10 and embeds 712 bilingual event definitions from the
upstream MIT-licensed dataset.

Run `dotnet build PersianHolidays.csproj`, or reference the project from an
existing .NET application. Library source lives in `src/PersianHolidays/`.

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

Multi-day events match on each day they cover. Month and year queries return
one result per matching date with the same event ID. For example, World
Immunization Week appears on April 24–30, and the 16 Days of Activism against
Gender-Based Violence spans November 25–December 10.

Yearless queries omit weekday-based rules and Easter. With a year, weekday
rules use the query's adapter or the calendar instance's default adapter.
Multi-day rules stop at an uncertain month boundary when the query lacks
the year or calendar adapter needed to determine that month's length.
The built-in adapter uses .NET's Persian, Gregorian, and arithmetic Hijri
calendars. Supply an `ICalendarAdapter` to match another calendar implementation,
such as a local Hijri calendar based on observed moon sightings. Adapters return
weekdays from Sunday (0) through Saturday (6). A year of 0 requests the maximum
possible month length for a yearless query.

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
