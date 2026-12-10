# Stage 8: Reports Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Reports page with thirty reports over data WellStrap already holds, each filtered the same ways, shown on screen, printable, and downloadable as an Excel workbook.

**Architecture:** A report is a class that declares itself (key, group, title, data permission, filters, columns) and returns rows; every row names the well or battery it is about. One runner applies permissions, the access scope, the standard filters, grouping, totals and the row caps. One application service lists, runs and downloads. One React page draws any report from what the server says about it; Pre-pull alone has its own layout. Reports read stored figures and never recalculate.

**Tech Stack:** ABP 11 / .NET 11, EF Core (LINQ over repositories; SQLite in tests), ClosedXML for the workbook, React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-8-reports-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- Permission: `WellStrap.Reports`, label "Reports". A report also needs its data permission: `WellStrap.Wells`, `WellStrap.Gauging` or `WellStrap.Production`.
- Every report starts from `Scope.VisibleWellIdsAsync()` or `Scope.VisibleBatteryIdsAsync()`. A report cannot be registered without passing `EveryReportTests`.
- Reports read: `BatteryDailyVolume`, tank and meter daily volumes, `WellDailyAllocation`, `BatteryDailyAllocation`, entries, tests, history rows, downhole records. No report calls a calculator.
- Screen cap 2,000 rows; workbook cap 100,000 rows. Both say when they cut.
- Date ranges are inclusive at both ends; an end before the start is refused with `WellStrap:Reports:EndBeforeStart`. A range longer than 366 days is refused with `WellStrap:Reports:RangeTooLong`, except on month-range reports, which allow 60 months.
- Numbers are rounded as the screens they come from round them (barrels to 0.01, gas to whole MCF unless the screen shows decimals, depths as stored).
- Service methods go through `Scope` and `EveryServiceMethodTests`; report service routes are pinned in `ApiRoutesTests`.
- No report route changes data. All three are reads; run and download are POST only because their input is a body.
- Tests first; a test is watched failing before its code is written.

## Review Focus

1. A limited user's totals and counts: Active wells by month, Production summary and Stock on hand must not add in what the user cannot see.
2. A well that moved battery, route or lease inside the date range: each day's row sits under where the well was that day, and filtering by route uses the assignment on that day, not today's.
3. Empty and thin data: a battery with no days in range, a well never tested, a string with no components, a tenant with no wells. Every report answers "nothing found" and the workbook still opens.
4. A report key or filter value sent by hand that the user may not use: unknown key, another tenant's battery id, a lease outside the user's access. Refused or empty, never an error page or another tenant's rows.
5. Workbook cells: text beginning with `=`, `+`, `-` or `@` (a comment typed by a user) is written as text, never as a formula; dates are dates; long text does not break the file; the file name is clean for any report title and dates.

---

### Task 1: The engine, the permission, and the first report

**Files:**
- Create: `src/...Application.Contracts/Reports/ReportDtos.cs`, `IReportsAppService.cs`
- Create: `src/...Application/Reports/Report.cs`, `ReportFilters.cs`, `ReportRunner.cs`, `ReportsAppService.cs`, `Wells/WellListReport.cs`
- Modify: permissions (constant, definition, `en.json`), `en.json` error sentences
- Test: `test/...Tenancy.Tests/Reports/ReportTestBase.cs`, `ReportRunnerTests.cs`, `EveryReportTests.cs`, `WellListReportTests.cs`; `ApiRoutesTests.cs`

**Interfaces — Produces:**
```csharp
public enum ReportGroup { Wells, Downhole, WellProduction, BatteryProduction, Injection }
public enum ReportDates { None, AsOf, Day, Range, MonthRange }
public enum ColumnType { Text, Date, Month, Integer, Number }
[Flags] public enum ReportFilterSet { None = 0, Operator = 1, Lease = 2, Battery = 4, Route = 8, Foreman = 16, Superintendent = 32,
    Wells = Operator | Lease | Battery | Route | Foreman | Superintendent, Batteries = Operator | Battery | Route | Foreman | Superintendent }
public record ReportColumn(string Key, string Label, ColumnType Type, int Decimals = 0, bool Total = false);
public record ReportRow(object?[] Cells, Guid? WellId = null, Guid? BatteryId = null, string? Group = null, string? Note = null);
public record ReportRequest(DateOnly? From, DateOnly? To, Guid? OperatorId, Guid? LeaseId, Guid? BatteryId, Guid? RouteId,
    Guid? ForemanId, Guid? SuperintendentId, Guid? WellId, Guid? RecordId, string? Option);
public abstract class Report : ITransientDependency {
    public abstract string Key { get; }            // kebab-case, unique: "well-list"
    public abstract ReportGroup Group { get; }
    public abstract string Title { get; }
    public abstract string Description { get; }    // one line, shown on the Reports page
    public abstract string DataPermission { get; }
    public abstract ReportDates Dates { get; }
    public virtual ReportFilterSet Filters => ReportFilterSet.Wells;
    public virtual bool NeedsWell => false;        // String tally, Pre-pull
    public virtual IReadOnlyList<(string Value, string Label)> Options => [];   // e.g. "range" | "latest"
    public abstract IReadOnlyList<ReportColumn> Columns { get; }
    public abstract Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context);
}
public class ReportContext { ReportRequest Request; DateOnly From; DateOnly To; DateOnly Today;
    IReadOnlyCollection<Guid> WellIds;      // visible ∩ filters, as of To
    IReadOnlyCollection<Guid> BatteryIds;   // visible ∩ filters
    Task<IReadOnlyDictionary<DateOnly, ...>> // helpers as the builder finds needed
}
```
- `ReportFilters.ResolveAsync(request, report, scope)` → the context. A well matches Route, Foreman, Superintendent, Battery by its completions' assignment in effect on `To` (reports that list days re-check per day, Task 8). A battery matches Operator through its lease's operator and Route/Foreman/Superintendent through its own assignment if batteries carry one, else through any well flowing to it on `To`; the builder records which in the ledger.
- DTOs: `ReportInfoDto { Key, Group, Title, Description, Dates, Filters (names), NeedsWell, Options, Columns }`, `RunReportDto` (the request plus `Key`), `ReportResultDto { Info, RanAt, FiltersText, Groups: [{ Heading, Rows: object?[][], Notes, Subtotals }], Totals, RowCount, ShownCount, CutOff }`, `ReportChoicesDto { Operators, Leases, Batteries, Routes, Foremen, Superintendents }` (id + name; only what the caller can see).
- Service: `GetListAsync()`, `GetChoicesAsync()`, `RunAsync(RunReportDto)`, `DownloadAsync(RunReportDto)` (Task 2). Routes: `GET /api/app/reports`, `GET /api/app/reports/choices`, `POST /api/app/reports/run`, `POST /api/app/reports/download`.
- Runner: checks Reports + data permission (else `AbpAuthorizationException`); unknown key → `EntityNotFoundException`; validates dates; orders groups as the report returned them; subtotals and totals only for `Total` columns, nulls skipped; cuts to the cap after totalling the whole result so totals are of everything.
- `WellListReport` ("well-list", Wells, no dates, groups by lease): lease, well number, operator, status, class, lift, API number, county, state, battery, route, foreman. Uses the existing well list query with `OnlyWellIds`.

- [ ] **Step 1: Failing tests.**
  - `ReportRunnerTests` with two fake reports registered in the test module: totals and subtotals add only `Total` columns and skip nulls; groups keep first-seen order; over the cap `CutOff` is true, `ShownCount` is the cap, `RowCount` and totals are of all rows; end before start and too long a range are refused with their codes; unknown key not found; without Reports refused; with Reports and without the data permission refused and absent from `GetListAsync`.
  - `EveryReportTests`: a theory over every `Report` in the container. In a tenant seeded by `ReportTestBase.SeedEverythingAsync()` (two routes, two batteries, wells on each, a week of gauging, tests, allocations, injection, downhole records, one survey): as a limited user with nothing assigned every report returns no rows; as a user limited to route 1 every row's `WellId` is a route-1 well or its `BatteryId` a visible battery, and every row has one of the two; as an unlimited user every report returns at least one row (so no report passes by being empty). Reports whose rows are counts are listed in an `Aggregates` table and need their own test (Task 4).
  - `WellListReportTests`: rows and grouping for a known set; each standard filter narrows it; another tenant's battery id as a filter gives no rows.
  - `ApiRoutesTests`: the four routes.
- [ ] **Step 2:** Run `dotnet test $TEN --filter FullyQualifiedName~Reports`. Expected: does not compile.
- [ ] **Step 3:** Implement the engine and the well list report.
- [ ] **Step 4:** Run the filter plus `EveryServiceMethodTests` and the route tests. Expected: PASS.
- [ ] **Step 5:** Commit: "Reports: the engine, the permission and the well list".

### Task 2: The workbook

**Files:** add ClosedXML to the Application project; create `Application/Reports/ReportWorkbook.cs`; modify `ReportsAppService.cs`; test `Reports/ReportWorkbookTests.cs`.

**Interfaces — Produces:** `ReportWorkbook.Write(ReportResult result, string tenantName, string userName) : byte[]`; `ReportWorkbook.FileName(string title, DateOnly? from, DateOnly? to) : string`; `DownloadAsync` returns `IRemoteStreamContent` with content type `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`.

- [ ] **Step 1: Failing tests** (reading the bytes back with ClosedXML): rows 1–3 hold title, tenant and filters, run time and user; header on row 5, frozen; the group name is the first column of every data row; dates are date cells, numbers numeric with the column's decimals; a subtotal row after each group and a total row at the end, as values; text starting with `=`, `+`, `-`, `@` is a text cell equal to what was typed; a 5,000-character comment round-trips; over 100,000 rows the sheet has 100,000 and row 4 says it was cut; an empty result writes a sheet with the header and "Nothing found"; `FileName("Meter volumes, daily", d1, d2)` is `Meter volumes daily 2026-12-01 to 2026-12-03.xlsx` and holds only letters, digits, spaces, `.`, `_`, `-`.
- [ ] **Step 2:** Run; expected FAIL (type missing).
- [ ] **Step 3:** Implement. If ClosedXML cannot be restored, stop and record it; do not substitute a hand-written XML writer without a ruling.
- [ ] **Step 4:** Run; PASS. Route test for download passes.
- [ ] **Step 5:** Commit: "Reports: Excel workbook".

### Task 3: The Reports screens

**Files:** create `react/src/features/reports/{api.ts, ReportsPage.tsx, ReportPage.tsx, ReportFilters.tsx, ReportTable.tsx, search.ts, testData.ts}` with tests; modify the router, `react/src/test/render.tsx`, the main navigation, print styles.

**Interfaces — Consumes:** the four routes and DTOs of Tasks 1–2.
**Interfaces — Produces:** routes `/reports` and `/reports/$key`; `parseReportSearch(raw)` keeping `from, to, operatorId, leaseId, batteryId, routeId, foremanId, superintendentId, wellId, recordId, option, run`; `<ReportTable result />` reused by nothing else.

- [ ] **Step 1: Failing tests.**
  - ReportsPage: groups in the order Battery production, Well production, Injection, Wells, Downhole, each report a link with its description; "Find a report" narrows by title and description; with no reports, says so; the nav shows Reports only with the permission.
  - ReportPage: shows only the filters the report declares; dates default to the first of this month through today (Range), today (Day, AsOf), this month and the two before (MonthRange); nothing runs until **Run**; after Run the address carries the filters and `run=1`, and opening that address runs at once; groups with headings, subtotals, a grand total, numbers right-aligned with their decimals, dates formatted; "Nothing found" with the filters in words; the cut-off note with both counts; a refusal shown; **Print** calls `window.print`; **Download Excel** posts the same input and saves the returned file under the server's file name; both disabled until a run.
  - Filter choices come from `/reports/choices`; a filter the user has only one choice for is still shown.
- [ ] **Step 2:** `npx vitest run src/features/reports`. Expected: FAIL.
- [ ] **Step 3:** Implement. Print: `@media print` hides navigation, filters and buttons, shows a heading block (tenant, title, filters, printed date), sets landscape for reports with more than eight columns.
- [ ] **Step 4:** Tests pass; `npx tsc -b` clean.
- [ ] **Step 5:** Commit: "Reports page and the report screen".

### Task 4: Wells reports

One class and one test class each, under `Application/Reports/Wells/` and `Tenancy.Tests/Reports/Wells/`. Each test seeds a small known history and checks rows and order by hand-worked values.

| Key | Dates | Group by | Columns | Notes |
|---|---|---|---|---|
| `well-status-history` | None | Well | effective date, status, class, lift, battery, route, foreman, superintendent, engineer, comments | newest first within a well |
| `well-status-changes` | Range | — | date, lease, well, completion, old status, new status, old lift, new lift, comments | a row where status differs from the row before it; the first row of a completion counts as a change from nothing only when it falls in the range |
| `active-wells-by-month` | MonthRange | — | month, active at month end, became active, became inactive | counts of visible wells only; "active" is the status's active flag; in `Aggregates` |
| `assignment-changes` | Range | — | date, lease, well, what changed, from, to | one row per changed thing among battery, route, foreman, superintendent, engineer |
| `driving-directions` | None | Lease | well, wellbore, county, state, latitude, longitude, general location, driving directions | |

- [ ] Tests first for each, watched failing; implement; `EveryReportTests` passes with the five added.
- [ ] `ActiveWellsByMonthReportTests` includes: a user limited to route 1 gets counts of route-1 wells only (Review Focus 1).
- [ ] Commit: "Reports: wells".

### Task 5: Downhole reports

| Key | Dates | Group by | Columns |
|---|---|---|---|
| `wellbore-and-perforations` | AsOf | Well | wellbore, total depth, plug-back depth, completion, top, bottom, shots per foot, status (open/closed), date perforated, date closed |
| `casing` | AsOf | Well | wellbore, string, run date, quantity, component, size, weight, grade, length, top, bottom |
| `rods-and-tubing` | AsOf, or Option `run-in-range` with Range | Well | as casing, plus string kind (tubing/rods) and pulled date |
| `string-tally` | None; `NeedsWell`, `RecordId` = string | — | position, quantity, component, size, weight, grade, length, running length, top, bottom |
| `cement` | None | Well | wellbore, string or interval, top, bottom, volume, top found by, date, comments |

- "In the hole as of" uses the same rule the schematic uses for a date; the builder calls that rule, not a copy.
- [ ] Tests first for each (a pulled string is absent as of today and present as of a date it was in; `run-in-range` lists it), watched failing; implement; `EveryReportTests` passes.
- [ ] `string-tally` with a string of another well, or outside access: not found.
- [ ] Commit: "Reports: downhole".

### Task 6: Pre-pull

**Files:** `Application/Reports/Downhole/PrePullReport.cs`; contracts gain `ReportResultDto.Sheet` (optional: `{ Heading, Facts: [{Label, Value}], Sections: [{ Title, Columns, Rows }] }`); `react/src/features/reports/PrePullSheet.tsx`; `ReportWorkbook` writes sections one under another.

- Key `pre-pull`, AsOf, `NeedsWell`. Facts: total depth, plug-back depth, kelly bushing height, depths from, status, lift, battery, route. Sections per wellbore: casing, tubing (with run date), rods (with run date), open perforations, plugs and junk, last fluid level. An empty section says "None in the hole".
- [ ] Tests first: server shape for a known well as of two dates; the sheet renders facts and sections and prints on its own; workbook has the sections; a well outside access is not found. Watched failing.
- [ ] Implement. `EveryReportTests` treats it by `WellId` like the rest.
- [ ] Commit: "Reports: pre-pull sheet".

### Task 7: Battery production reports

| Key | Dates | Group by | Columns | Source |
|---|---|---|---|---|
| `daily-production` | Range | Battery | date, oil, water, gas, comments; Note "est." where estimated | battery daily volume; sheet comments |
| `production-summary` | Range | — | battery, days gauged, oil total, water total, gas total, oil/day, water/day, gas/day | same |
| `production-against-average` | Day + Option days (7, 10, 30) | — | battery, oil, average oil, difference, percent; the same for water and gas | same |
| `tank-gauges` | Range | Battery | date, tank, product, feet, inches, barrels, water in oil, estimated | gauge entries and tank daily volume |
| `stock-on-hand` | Day | Battery | tank, product, capacity, barrels on hand, percent full | latest tank stock on or before the day |
| `run-tickets` | Range | Battery | date, ticket number, tank, disposition, purchaser, gross barrels, net barrels, gravity, BS&W | run tickets |
| `meter-volumes-daily` | Range | Battery | date, meter, product, reading, adjustment, volume, estimated | meter readings and meter daily volume |
| `meter-volumes-monthly` | MonthRange | Battery | month, meter, product, first reading, last reading, total, days, average per day | same |
| `missing-gauges` | Range | Battery | date, tank or meter, what is missing | days with no entry and no "no gauge" mark, up to the battery's last entered day |
| `battery-setup` | None | Battery | kind (tank, meter, well), name, product or status, size or type, closed through | setup and current assignments |

- [ ] Tests first for each. `daily-production` and `production-summary` include an agreement test: the report's figures equal what the gauging service returns for the same battery and days. Watched failing.
- [ ] `production-summary` and `stock-on-hand` for a user limited to one battery total only that battery (Review Focus 1).
- [ ] A battery with no days in range appears in `production-summary` with zeros only if it is active; otherwise it is absent. Recorded in the test.
- [ ] Implement; `EveryReportTests` passes.
- [ ] Commit: "Reports: battery production".

### Task 8: Well production reports

| Key | Dates | Group by | Columns | Permission |
|---|---|---|---|---|
| `well-test-detail` | Range, Option `latest` | Lease | well, completion, test date, hours, oil, water, gas (rates per day), used for allocation, comments | Gauging |
| `last-test-of-month` | MonthRange | — | month, lease, well, completion, test date, oil, water, gas | Gauging |
| `daily-well-production` | Range, Option group by `lease` or `battery` | Lease or Battery | date, well, completion, oil, water, gas | Production |
| `well-allocations-daily` | Range | Battery | date, well, completion, oil, water, gas, test date, test age in days, oil share, water share, gas share, producing | Production |
| `well-allocations-monthly` | MonthRange | Lease | month, well, completion, oil, water, gas, days allocated, days in month | Production |
| `fluid-levels` | Range, Option `latest` | Lease | well, completion, date, kind, depth to fluid, stable, comments, last test date, oil, water, gas | Gauging |

- Each day's row goes under the battery the allocation row names, and the route filter is applied with the completion's assignment on that day (Review Focus 2).
- [ ] Tests first for each. `daily-well-production` sums per battery per day to the battery allocation's figures; `well-allocations-monthly` equals the production service's monthly figures. A well that moved from route 1 to route 2 mid-range appears under route 1 for the days before only. Watched failing.
- [ ] Implement; `EveryReportTests` passes.
- [ ] Commit: "Reports: well production".

### Task 9: Injection reports

| Key | Dates | Group by | Columns |
|---|---|---|---|
| `injection-daily` | Range | Lease | date, well, product, reading, adjustment, volume, tubing pressure, casing pressure, comments |
| `injection-monthly` | MonthRange, Option subtotal by `lease` or `battery` | Lease or Battery | month, well, product, volume, days read, lowest and highest tubing pressure |

- [ ] Tests first, including agreement with the injection service's daily volumes; watched failing; implement; `EveryReportTests` passes with all thirty registered and a test asserts the count is thirty with unique keys.
- [ ] Commit: "Reports: injection".

### Task 10: Roles, guide and wrap-up

- [ ] `StarterRoles`: add `WellStrap.Reports` to all four; update `StarterRolesTests`. Existing tenants' roles are not changed (the stage 7 rule); the guide tells the administrator to tick Reports on roles made before this upgrade.
- [ ] Guide step 18: upgrade (no new tables, one permission); Reports in the navigation; one report from each group; check Daily production's total for a battery against the Production page; print one; open one workbook; as a limited user, the same report shows only their batteries; Pre-pull for Mesa Verde Unit # 5.
- [ ] `docs/mockups/stage-8/README.md` "what was built differently"; spec "As built"; parent design's open items (net and target reports, regulatory monthly, well performance, alternate production month, user-defined exports, graphs).
- [ ] Full `dotnet test` (background, poll), `npm test`, type check, build. Look at the Reports page, one tabular report with groups, the Pre-pull sheet, and open one workbook's bytes back to check it.
- [ ] Final review against the Review Focus list; Critical and Important findings fixed test-first; the rest ledgered.
