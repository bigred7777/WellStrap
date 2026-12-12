# Stage 17: Time zones — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each tenant has one time zone, and that zone's clock decides "today" and "now" on the server and in the browser.

**Architecture:** Pure zone arithmetic in `ZoneRules`. One domain service, `TenantClock`, reads the tenant's value of ABP's time zone setting and is the only product code that reads the clock. The server's clock becomes UTC for stamps; event times are marked so that normalization never touches them. The browser gets the zone with the application configuration and works out today in it.

**Tech stack:** ABP 11 (`IClock`, `ISettingProvider`, `ITimezoneProvider`, setting management), .NET `TimeZoneInfo` with IANA names, React 19, `Intl.DateTimeFormat`.

**Spec:** `docs/superpowers/specs/2026-12-12-wellstrap-stage-17-time-zones-design.md`

## Global Constraints

- Dates stay dates and event times stay wall-clock times with no zone. No data migration.
- Zones are IANA names. A tenant with no value uses the server's zone. The host side uses the server's zone.
- A time inside the hour skipped in spring is read as the same minutes past the next hour. A time inside the hour repeated in autumn is read as the first of the two.
- No new permission.
- Event times go to and from the API exactly as typed, with no zone and no "Z".
- The research database's name, its rows and its identifiers never appear in the repository.
- Commits are under Jeffrey Grizzle's name with the session trailers. Nothing is pushed without being asked.

## Review Focus

1. A tenant's zone setting holding a name the server does not know (set by hand, or a zone dropped by an OS update): the clock falls back to the server's zone and nothing throws.
2. A down time typed inside the skipped spring hour, and one inside the repeated autumn hour: hours are counted by the stated rules, never negative.
3. An event's times after the clock becomes UTC: stored, read back and sent with the same wall-clock value and no offset.
4. A user whose device is in a zone a day ahead of or behind the tenant: date boxes and "today" use the tenant's day.
5. The host side, and a page drawn before the configuration has loaded: no zone yet; the device's clock is used and nothing throws.

Each has its test in the task that owns the code (tasks 2, 1, 2, 7, 7).

---

### Task 1: Zone arithmetic

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Timing/ZoneRules.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Timing/ZoneRulesTests.cs`

**Interfaces:**
- Produces, all static on `ZoneRules`:
  - `DateTime ToUtc(TimeZoneInfo zone, DateTime wall)` — applies the skipped and repeated rules; result `Kind` Utc.
  - `DateTime ToWall(TimeZoneInfo zone, DateTime utc)` — result `Kind` Unspecified.
  - `decimal Hours(TimeZoneInfo zone, DateTime wallFrom, DateTime wallTo)` — real hours, exact, negative when `wallTo` is earlier.
  - `decimal HoursIn(TimeZoneInfo zone, DateOnly day)` — 23, 24 or 25 (or the zone's own, for a half-hour change).
  - `string ShortName(TimeZoneInfo zone, DateTime wall)` — "EST"/"EDT", "CST"/"CDT", "MST"/"MDT", "MST" for Phoenix, "PST"/"PDT", "AKST"/"AKDT", "HST" for the seven zones the design lists; "UTC" for UTC; otherwise `UTC−06:00` style from the offset in force.
  - `string DisplayName(string ianaName)` — "Central (Chicago)" for the seven; otherwise the IANA name.
  - `IReadOnlyList<(string Name, string Display)> Usual` — the seven, in the design's order.

- [ ] **Step 1: Write the failing tests** with `America/Chicago` (spring 2026-03-08 02:00, autumn 2026-11-01 02:00), `America/Phoenix`, `UTC`:
  - `ToUtc` of 2026-12-11 18:30 Chicago is 2026-12-12 00:30Z; of 2026-07-01 12:00 is 17:00Z.
  - `ToUtc` of 2026-03-08 02:30 (skipped) equals `ToUtc` of 03:30.
  - `ToUtc` of 2026-11-01 01:30 (repeated) is 06:30Z, the first (daylight) one.
  - `ToWall` round-trips an ordinary time.
  - `Hours` 2026-03-07 23:00 to 2026-03-08 04:00 is 4; 2026-10-31 23:00 to 2026-11-01 04:00 is 6; an ordinary five hours is 5; reversed is −5.
  - `Hours` from inside the skipped hour to after it is never negative.
  - `HoursIn` 2026-03-08 is 23, 2026-11-01 is 25, 2026-06-01 is 24; Phoenix is 24 on both.
  - `ShortName` Chicago in January "CST", in July "CDT"; Phoenix "MST" in July; UTC "UTC"; `America/Halifax` in January "UTC−04:00".
  - `DisplayName("America/Chicago")` "Central (Chicago)"; `DisplayName("America/Halifax")` "America/Halifax".

- [ ] **Step 2: Run to see them fail**

Run: `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter "FullyQualifiedName~ZoneRulesTests"`
Expected: build error, `ZoneRules` does not exist.

- [ ] **Step 3: Implement `ZoneRules`** with `TimeZoneInfo.IsInvalidTime`, `IsAmbiguousTime` and `GetAmbiguousTimeOffsets` (the larger offset is the first occurrence).

- [ ] **Step 4: Run to see them pass.** Expected: PASS.

- [ ] **Step 5: Commit** `feat: zone arithmetic for wall-clock times`

---

### Task 2: The tenant's clock, a UTC server clock, and untouched event times

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Timing/TenantClock.cs`
- Modify: `src/WellheadDynamics.WellStrap.Domain/WellStrapDomainModule.cs` (`AbpClockOptions.Kind = DateTimeKind.Utc`)
- Modify: `src/WellheadDynamics.WellStrap.Domain/Wells/Events/WellEvent.cs`, `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/Events/WellEventDtos.cs`, `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/WellDtos.cs` (`[DisableDateTimeNormalization]` on `DownFrom`, `BackOn`, `DownSince`)
- Create: `test/WellheadDynamics.WellStrap.TestBase/TestClock.cs`; modify the test base module to register it in place of `IClock`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Timing/TenantClockTests.cs`, `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/EventTimesOverHttpTests.cs`

**Interfaces:**
- Consumes: Task 1's `ZoneRules`.
- Produces:
  ```csharp
  /// The moment, as the tenant's zone has it.
  public sealed record TenantNow(TimeZoneInfo Zone, string ZoneName, bool IsSet, DateTime Utc, DateTime Now)
  {
      public DateOnly Today => DateOnly.FromDateTime(Now);
      public string ShortName => ZoneRules.ShortName(Zone, Now);
      public decimal Hours(DateTime wallFrom, DateTime wallTo) => ZoneRules.Hours(Zone, wallFrom, wallTo);
      public decimal HoursIn(DateOnly day) => ZoneRules.HoursIn(Zone, day);
  }

  public class TenantClock : ITransientDependency   // Domain
  {
      public virtual Task<TenantNow> NowAsync();
      public virtual Task<DateOnly> TodayAsync();
      public static TimeZoneInfo? Find(string? ianaName);   // null when empty or unknown
      public static string ServerZoneName { get; }          // the server's zone as an IANA name; "UTC" when it has none
  }
  ```
  - The zone is `ISettingProvider.GetOrNullAsync(TimingSettingNames.TimeZone)` for the current tenant; empty or unknown gives the server's zone with `IsSet` false. On the host side the setting is not read.
  - `TestClock : IClock` — `Kind` Utc, `Now` is `Fixed ?? DateTime.UtcNow`, with `static AsyncLocal<DateTime?> Fixed` and `IDisposable At(DateTime utc)`.

- [ ] **Step 1: Write the failing tests** in `TenantClockTests` (base `WellsTestBase`, each with `TestClock.At(2026-12-12 02:30Z)`):
  - a tenant set to `America/Chicago`: `Now` 2026-12-11 20:30, `Today` Dec 11, `ShortName` "CST", `IsSet` true, `ZoneName` "America/Chicago".
  - a tenant set to `Pacific/Auckland`: `Today` Dec 12 (15:30).
  - a tenant with no value: `IsSet` false and `Now` equals the instant in `TimeZoneInfo.Local`.
  - a tenant whose value is `America/Chicgo` (Review Focus 1): as the unset one; nothing throws.
  - the host side: the server's zone; the tenant setting is not consulted.
  - two tenants with different zones read in turn give different days.
  - In `EventTimesOverHttpTests` (Review Focus 3): `System.Text.Json` with the host's configured options serializes a `WellEventDto` whose `DownFrom` is 2026-12-11 18:30 as `"2026-12-11T18:30:00"` (no `Z`, no offset), and reads `"2026-12-11T18:30:00"` back to the same value with `Kind` Unspecified; a `ReportResultDto.RanAt` of a UTC instant serializes with a `Z`.
  - In the Tenancy tests: an event saved with `DownFrom` 18:30 and read back in a second unit of work has 18:30 and its `HoursDown` rule tests still pass.

- [ ] **Step 2: Run to see them fail.** Expected: build error, `TenantClock` does not exist.

- [ ] **Step 3: Implement.** Set the clock kind, add the attributes, register `TestClock`.

- [ ] **Step 4: Run** the new tests and `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "FullyQualifiedName~Event"`. Expected: PASS.

- [ ] **Step 5: Commit** `feat: a tenant's clock, and a UTC clock for stamps`

---

### Task 3: Every "today" and "now" comes from the tenant's clock

**Files:**
- Modify: every file under `src/` that reads `Clock.Now`, `_clock.Now` or `DateTime.Now/UtcNow/Today` (26 places in `PumpingUnitManager`, `AccessScope`, `StringManager`, `CompletionManager`, `WellEventManager`, `EntryDay`, `DownholeManager`, `RegulatoryReader`, `EntryManager`, `ProductionAppService`, `ReportsAppService`, `ReportRunner`, `WellEventReports`, `WellTestsAppService`, `InjectionAppService`, `WellEventsAppService`, `DemoDataAppService`, `GaugingAppService`)
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Timing/OnlyTheTenantClockReadsTheClockTests.cs`, `test/WellheadDynamics.WellStrap.Tenancy.Tests/Timing/TodayIsTheTenantsTests.cs`

**Interfaces:**
- Consumes: `TenantClock.NowAsync()`, `TodayAsync()`.
- Produces: no new public surface. A synchronous `Today` property becomes an awaited local or a `TodayAsync()` method on the same class.

- [ ] **Step 1: Write the failing tests**
  - `OnlyTheTenantClockReadsTheClockTests`: walks `src/**/*.cs` (not `Migrations`, `bin`, `obj`) from the repository root and fails, listing file and line, on `Clock.Now`, `_clock.Now`, `DateTime.Now`, `DateTime.UtcNow`, `DateTime.Today` or `DateTimeOffset.Now` anywhere but `Timing/TenantClock.cs`.
  - `TodayIsTheTenantsTests`, with `TestClock.At` and a tenant zone so that the tenant's date differs from UTC's:
    - instant 2026-12-12 02:30Z, zone Chicago (tenant's day Dec 11): a gauging entry dated Dec 11 is accepted, Dec 12 refused as after today; a well test dated Dec 12 refused; a completion change effective Dec 12 refused where the rule forbids the future.
    - instant 2026-12-11 20:00Z, zone Auckland (tenant's day Dec 12): a gauging entry dated Dec 12 is accepted.
    - the reports page's default dates end on the tenant's today.
    - a demo load in the Chicago tenant at the first instant dates its latest gauging on Dec 11 or earlier.

- [ ] **Step 2: Run to see them fail.** Expected: the scan lists the 26 places; the day tests fail on Dec 12.

- [ ] **Step 3: Replace each use.** Run the whole Tenancy suite's affected areas after each service.

- [ ] **Step 4: Run** the two new test classes and `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests`. Expected: PASS.

- [ ] **Step 5: Commit** `feat: today and now come from the tenant's clock`

---

### Task 4: Hours down through the zone

**Files:**
- Modify: `src/WellheadDynamics.WellStrap.Domain/Wells/Events/Downtime.cs`, `WellEventManager.cs`, `src/WellheadDynamics.WellStrap.Domain/Production/AllocationRules.cs`, `AllocationCalculator.cs`, `src/WellheadDynamics.WellStrap.Application/Wells/Events/WellEventsAppService.cs`, `src/WellheadDynamics.WellStrap.Application/Reports/Wells/WellEventReports.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/DowntimeTests.cs` (existing, extended), `test/WellheadDynamics.WellStrap.Domain.Tests/Production/AllocationRulesTests.cs` (existing, extended), `test/WellheadDynamics.WellStrap.Tenancy.Tests/Timing/HoursDownInTheZoneTests.cs`

**Interfaces:**
- Consumes: `ZoneRules`, `TenantNow`.
- Produces:
  - `Downtime.HoursDown(IEnumerable<DownInterval> intervals, DateOnly day, TimeZoneInfo zone)` — 0 to the day's length.
  - `Downtime.HoursDown(intervals, DateTime from, DateTime to, DateTime now, TimeZoneInfo zone)` — all wall-clock.
  - `AllocationRules.Participant` gains `decimal DayHours` (default 24); `UpShare` is `(DayHours − clamp(HoursDown, 0, DayHours)) / DayHours`.
  - The "time in future" rule compares with `TenantNow.Now` plus the existing grace; its message names the tenant's time: "That time has not come yet. It is {time} {short name}."

- [ ] **Step 1: Write the failing tests**
  - `DowntimeTests`: Chicago, down 2026-03-07 23:00 to 2026-03-08 04:00: hours on Mar 7 are 1, on Mar 8 are 3 (not 4); a well down all of 2026-03-08 has 23, all of 2026-11-01 has 25. Existing cases pass a fixed-offset zone and keep their expected values.
  - `AllocationRulesTests`: a participant down 11.5 of a 23-hour day has `UpShare` 0.5; down 25 of 25 has 0; the default stays out of 24.
  - `HoursDownInTheZoneTests`, instant 2026-12-12 03:12Z, tenant Chicago: a well marked down at 2026-12-11 18:30 and still down shows 2.7 hours (not 8.7); a down time of 2026-12-11 23:45 is refused as in the future, and 21:10 is accepted; an event from 2026-03-07 23:00 to 2026-03-08 04:00 has 4.0 hours down; the downtime report for March 8 counts 3 hours for it.
  - (Review Focus 2) down from 2026-03-08 02:30 to 03:15 is refused or counted as a non-negative number, per the rule that 02:30 reads as 03:30: assert the event is refused as back on before down.

- [ ] **Step 2: Run to see them fail.** Expected: the March cases give 5 and 24; the still-down case 8.7.

- [ ] **Step 3: Implement.**

- [ ] **Step 4: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests` and the Tenancy tests filtered on `Event|Allocation|Production|HoursDown`. Expected: PASS.

- [ ] **Step 5: Commit** `feat: hours down are counted through the tenant's zone`

---

### Task 5: Setting and reading the zone

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Timing/TimeZoneDtos.cs`, `src/WellheadDynamics.WellStrap.Application/Timing/TimeZoneAppService.cs`, `src/WellheadDynamics.WellStrap.Application/Timing/TimeZoneConfigurationContributor.cs`
- Modify: `TenantAdminDtos.cs`, the tenant admin service and provisioner, `WellStrapDomainErrorCodes.cs`, `en.json`, `ReportDtos.cs` and `ReportRunner.cs`, `EveryServiceMethodTests.cs`, `ApiRoutesTests.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Timing/TimeZoneAppServiceTests.cs`, additions to the tenant admin tests and `EveryReportTests`

**Interfaces:**
- Produces:
  ```csharp
  public class TimeZoneDto { string Zone; string Display; bool IsSet; DateTime Now; DateOnly Today; string ShortName; }
  public class ZoneChoiceDto { string Name; string Display; }
  public class TimeZoneChoicesDto { List<ZoneChoiceDto> Usual; List<string> All; string Server; }
  public class SetTimeZoneDto { [Required] string Zone; }
  public interface ITimeZoneAppService
  {
      Task<TimeZoneDto> GetAsync();                    // any signed-in user
      Task<TimeZoneChoicesDto> GetChoicesAsync();      // any signed-in user
      Task<TimeZoneDto> UpdateAsync(SetTimeZoneDto input);   // Setup; tenant side only
  }
  ```
  - Routes: `GET /api/app/time-zone`, `GET /api/app/time-zone/choices`, `PUT /api/app/time-zone`.
  - `TimeZoneDto.Now` carries `[DisableDateTimeNormalization]`: it is the tenant's wall clock.
  - `CreateTenantDto.TimeZone` (optional string; unknown name refused) and `TenantDto.TimeZone` (null when not set) with `TimeZoneDisplay`.
  - Error `WellStrap:TimeZone:Unknown`: `"{Zone}" is not a time zone the server knows.` Error `WellStrap:TimeZone:HostHasNone` for `UpdateAsync` on the host side.
  - `ReportResultDto.RanAt` is the UTC instant; new `RanAtText` ("Dec 11, 2026 9:12 PM CST") and `Zone` (IANA).
  - The application configuration's `extraProperties.timeZone` is the effective IANA name for the caller's tenant (the server's on the host side).

- [ ] **Step 1: Write the failing tests**
  - `GetAsync` for an unset tenant: `IsSet` false, `Zone` the server's. After `UpdateAsync("America/Denver")`: `IsSet` true, `Display` "Mountain (Denver)", and at a fixed instant the right `Now`, `Today`, `ShortName`.
  - `UpdateAsync("America/Chicgo")` is refused with `WellStrap:TimeZone:Unknown`; without Setup it is refused; on the host side it is refused.
  - A change of zone moves no stored event time: an event's `DownFrom` reads the same before and after.
  - `GetChoicesAsync`: `Usual` is the seven in order; `All` contains `America/Halifax` and is sorted; `Server` is set.
  - Creating a tenant with `TimeZone = "America/Chicago"`: the list shows it; the new tenant's clock is Chicago's. With none: not set. With a bad name: refused, and no tenant is left behind.
  - One tenant's zone does not show for another.
  - A report run at a fixed instant in a Chicago tenant has `RanAt` that instant (UTC) and `RanAtText` "Dec 11, 2026 9:12 PM CST".
  - The configuration contributor puts the effective zone in `extraProperties.timeZone` (Host tests).
  - Guard and route tables updated.

- [ ] **Step 2: Run to see them fail.** Expected: build error.

- [ ] **Step 3: Implement.** The zone is written with the tenant setting manager; `All` comes from ABP's `ITimezoneProvider.GetIanaTimezones()`.

- [ ] **Step 4: Run** the new tests, the tenant admin tests, `EveryServiceMethod`, `EveryReport` and the Host tests. Expected: PASS.

- [ ] **Step 5: Commit** `feat: set and read a tenant's time zone`

---

### Task 6: The Setup page, the tenant dialog and the tenant list

**Files:**
- Create: `react/src/features/setup/timeZone.ts`, `react/src/features/setup/TimeZonePage.tsx`, `react/src/features/setup/ZoneField.tsx` and tests
- Modify: `SetupLayout.tsx`, `router.tsx`, `test/render.tsx`, `lib/api/errors.ts`, the tenants feature's api, dialog, list and tests

**Interfaces:**
- Consumes: Task 5's routes and DTOs.
- Produces:
  - `useTimeZone()`, `useTimeZoneChoices()`, `useSetTimeZone()`.
  - `ZoneField({ id, value, onChange, choices, hint? })`: a select of the usual zones plus "Other…"; choosing "Other…" shows a second select of every zone. A value not among the usual opens on "Other…".
  - Route `/setup/time-zone`, nav entry "Time zone" before "Demo data".

- [ ] **Step 1: Write the failing tests**
  - The page shows "Time zone", "The time there now" and "Today" from the service; an unset tenant shows the badge "not set: using the server's" and the button "Set the time zone"; a set one shows "Change".
  - The dialog shows the warning text from the design; saving sends `{ zone }` with PUT and the page shows the new zone; a refusal shows its sentence under the field.
  - Without Setup the page is not reachable (as other Setup pages).
  - `ZoneField`: lists the seven then "Other…"; "Other…" reveals every zone; a value of `America/Halifax` opens on "Other…" with Halifax chosen.
  - The tenant dialog has a required Time zone starting on the server's zone and sends `timeZone`; the list has a "Time zone" column showing the display name or "Not set: the server's, {zone}".

- [ ] **Step 2: Run to see them fail**, **Step 3: implement**, **Step 4: run** `npx vitest run src/features/setup src/features/tenants` and `npx tsc -b`. Expected: PASS.

- [ ] **Step 5: Commit** `feat(react): choose a tenant's time zone`

---

### Task 7: The browser's today, and the zone under a time field

**Files:**
- Create: `react/src/lib/tenantTime.ts` and test
- Modify: `react/src/lib/api/appConfig.ts`, `react/src/features/wells/format.ts` (`todayIso`), `react/src/features/production/month.ts` (`thisMonth`), `react/src/features/wells/events/format.ts` (`nowLocal`), `EventDialog.tsx`, `MarkDialogs.tsx`, the drilling day dialog, `react/src/features/reports/format.ts` and `ReportPage.tsx`, and their tests

**Interfaces:**
- Produces, in `tenantTime.ts`:
  - `setTenantZone(zone: string | null)`, `tenantZone(): string | null` — module state, set when the application configuration loads and cleared on sign-out.
  - `tenantNow(): { date: string; time: string }` — `YYYY-MM-DD` and `HH:mm` in the tenant's zone, or the device's when there is none or the name is not one the browser knows.
  - `zoneLabel(zone: string | null): string` — "Central time (Chicago)" for the seven, the IANA name otherwise, "" for none.
  - `ZoneHint()` — a small line of `zoneLabel(tenantZone())` for under a field; nothing when there is no zone.
  - `todayIso()`, `thisMonth()` and `nowLocal()` are built on `tenantNow()`.
  - `AppConfig` gains `extraProperties?: { timeZone?: string }`.

- [ ] **Step 1: Write the failing tests**
  - (Review Focus 4) device time 2026-12-12T03:12Z: with `America/Chicago`, `todayIso()` is `2026-12-11`, `thisMonth()` `2026-12`, `nowLocal()` 21:12; with `Pacific/Auckland`, `2026-12-12`. Device time 2026-12-01T03:00Z with Chicago: `thisMonth()` is `2026-11`.
  - (Review Focus 5) no zone, or `Not/AZone`: the device's date and no throw; `ZoneHint` renders nothing.
  - Loading the configuration sets the zone; a second tenant's configuration replaces it.
  - The gauging page opens on the tenant's today and its date box's `max` is that day when the device is a day ahead.
  - The mark-down, back-on and event dialogs and the drilling day dialog show "Central time (Chicago)" under their time fields; the mark-down dialog starts on the tenant's now.
  - A report shows "Ran Dec 11, 2026 9:12 PM CST" from `ranAtText`, on screen and in the print header.

- [ ] **Step 2: Run to see them fail**, **Step 3: implement**, **Step 4: run** `npm test` and `npx tsc -b`. Expected: PASS.

- [ ] **Step 5: Commit** `feat(react): today and now are the tenant's, and time fields say their zone`

---

### Task 8: The Excel file, the guide and the record

**Files:**
- Modify: the report's Excel export (to carry `RanAtText`), `docs/operations/first-run.md` (step 26), the parent design's stage table and open items, the stage 17 design ("As built"), `website/screens.html` and `website/images/mockups/` (the three stage 17 pictures under "Users, access and tenants" and "Setup")

- [ ] **Step 1: Write the failing test**: the Excel export's header says "Ran Dec 11, 2026 9:12 PM CST" for the report of Task 5's test.

- [ ] **Step 2: Run to see it fail, implement, pass.**

- [ ] **Step 3: Look** at the Setup page, the tenant dialog and a mark-down dialog as headless-browser screenshots at desktop and phone width.

- [ ] **Step 4: Write** guide step 26, the "As built" section, the parent design's row for stage 17 and its open item on event times, and add the pictures to the website's screens page.

- [ ] **Step 5: Whole-suite check and commit**

Run: `cd react && npm test && npx tsc -b && npm run build`, then `dotnet test` alone, then `dotnet ef migrations has-pending-model-changes`.
Expected: all pass; no pending model changes.

`docs: stage 17 as built, guide step 26, and the time zone screens on the website`
