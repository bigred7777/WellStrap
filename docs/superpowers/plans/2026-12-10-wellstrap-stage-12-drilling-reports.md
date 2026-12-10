# Stage 12: Daily Drilling Reports Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A drilling job is a well event with a daily report for each day: figures, a mud check, a time log whose hours work themselves out, a bit record, stage 10's costs by drilling class, a printable day page and three reports.

**Architecture:** Drilling adds records beside the stage 9 event and day and changes neither's shape: `DrillingJob` beside a `WellEvent` of the new category `Drilling`, `DrillingDay` beside a `WellEventDay`, `DrillingTimeLine` and `BitRun` under the drilling day, `DrillBit` under the job. A pure domain class, `DrillingRules`, holds every calculation (time-log hours, made today, day numbers, bit sums) and every screen and report calls it; only the day's `Hours` is written back, by `DrillingManager`. One application service, `DrillingAppService`, serves the job's and the day's pages; cost amounts are added to its answers only for a holder of Job costs. Three table reports join the stage 8 engine in a new group.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-10-wellstrap-stage-12-drilling-reports-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- No new permission and no change to `StarterRoles`. See: Wells. Change: Edit wells. Operations list: Setup. Amounts: Job costs; changing them: Edit job costs. Reports: Reports plus Wells. Field entry cannot create or change a Drilling event.
- `WellEventCategory.Drilling = 4`. A Drilling event has no `DownFrom`, `BackOn`, `ReasonId`, `WhatFailed`, `FailureCause` or `FailureDepth`; allocation and downtime never see it.
- An event's category cannot change to or from Drilling once it has a drilling day, a time-log line or a bit.
- Time log: `EndMinutes` is minutes after the day's start, 1 to 1,440, unique in the day, a multiple of 15. A line's hours = its `EndMinutes` less the one before it (0 for the first) ÷ 60. The day's `Hours` = the last `EndMinutes` ÷ 60, written to `WellEventDay.Hours` whenever the log changes and has a line.
- A typed clock time becomes `EndMinutes` as (clock − start) minutes, plus 1,440 when that is zero or less.
- Made today = depth − depth of the job's previous day (by date); null when either is null; for the first day the previous depth is the lowest-numbered bit's `DepthIn`, else null.
- Day number = 1-based place among the job's days in date order. Days from spud = date − (the wellbore's `SpudDate` ?? the job's first day).
- Bit hours and feet = sums of its runs; feet per hour = feet ÷ hours to one decimal, null when hours are 0.
- Depths 0 to 40,000 with one decimal; other ranges as in the design's section 6.
- Error codes `WellStrap:Drilling:<Rule>` (list in the design's section 7) and `WellStrap:DemoData:DrillingAlreadyLoaded`, with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests`.
- An upgrade adds tables and nullable columns and changes no existing row and no role. Existing tenants get the operations list from the data seeder.
- A workover's pages and their tests do not change.
- Tests first; a test is watched failing before its code is written. A test of what a later request sees reads in a fresh unit of work.

## Review Focus

1. Time log edges: a line ending exactly 24 hours after the start; a clock time equal to the start; a start-time change that would push a line past the day or onto another line; deleting the last line (the day's Hours is left as it was); lines sent out of order.
2. Amounts without Job costs: the job page's Cost and Cost to date, the day page's Costs today, by-class totals, the print view. The response itself must not carry them.
3. A limited user and ids sent by hand: a day id, bit id, run id or line id of a well outside access through a well they can see; a wellbore of another well as the job's wellbore; a bit of another job on a day's run.
4. Category rules by hand: a Drilling event sent with a down time; an existing workover switched to Drilling with a mark-down open; a Drilling event with records switched away; field-entry methods called on a Drilling event; a drilling job on a producing well leaving allocation unchanged.
5. Removal: a day, a job, a wellbore, a well, a bit with runs, an operation in use, each leaving no orphan row.

---

### Task 1: Drilling rules

**Files:**
- Create: `src/...Domain/Drilling/DrillingRules.cs`
- Test: `test/...Domain.Tests/Drilling/DrillingRulesTests.cs`

**Interfaces — Produces:**
```csharp
public record LogLine(int EndMinutes);
public record DayDepth(DateOnly Date, decimal? Depth);
public record BitTotals(decimal Hours, decimal Feet, decimal? FeetPerHour);
public static class DrillingRules {
    public const int DayMinutes = 1440; public const int Step = 15;
    public static int EndMinutes(TimeOnly start, TimeOnly clock);               // (clock − start), + 1440 when <= 0
    public static TimeOnly Clock(TimeOnly start, int endMinutes);
    public static bool IsNextDay(TimeOnly start, int endMinutes);               // start minutes + endMinutes >= 1440
    public static IReadOnlyList<decimal> Hours(IEnumerable<int> endMinutesInOrder);
    public static decimal? DayHours(IEnumerable<int> endMinutes);               // max ÷ 60, null when empty
    public static IReadOnlyList<decimal?> Made(IReadOnlyList<DayDepth> daysInDateOrder, decimal? firstBitDepthIn);
    public static int DaysFromSpud(DateOnly day, DateOnly? spud, DateOnly firstDay);
    public static BitTotals Bit(IEnumerable<(decimal? Hours, decimal? Feet)> runs);
    public static decimal? Mismatch(decimal? depthIn, decimal? depthOut, decimal feet); // (out − in) − feet, null when a depth is null or they agree
    public static bool StartChangeFits(TimeOnly oldStart, TimeOnly newStart, IEnumerable<int> endMinutes); // every clock time still 1..1440 after the new start and still unique
}
```

- [ ] **Step 1: Write the failing tests.** `Hours_run_from_the_start_through_midnight` (start 06:00; clocks 14:30, 15:00, 23:00, 23:30, 05:30, 06:00 → end minutes 510, 540, 1020, 1050, 1410, 1440; hours 8.5, 0.5, 8, 0.5, 6, 0.5; day 24.0); `A_clock_time_equal_to_the_start_is_the_end_of_the_day`; `Made_today_is_the_step_from_the_day_before` (420, 1850, 1850, null, 5120 with first bit in 0 → 420, 1430, 0, null, null); `Made_today_keeps_a_negative_step`; `The_first_day_is_blank_without_a_bit`; `Days_from_spud_uses_the_first_day_without_a_spud_date`; `Bit_totals_sum_runs_and_have_no_rate_at_zero_hours` (22.5 h 1,660 ft + 21 h 1,610 ft → 43.5, 3,270, 75.2); `Mismatch_is_blank_when_feet_agree_or_a_depth_is_missing`; `A_start_change_that_strands_a_line_does_not_fit` (06:00 → 07:00 with a line at 06:30 next day).
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter FullyQualifiedName~DrillingRules`. Expected: FAIL, `DrillingRules` not defined.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter. Expected: PASS.
- [ ] **Step 5: Commit** "Drilling rules".

### Task 2: Drilling operations list and drilling class

**Files:**
- Create: `src/...Domain.Shared/Drilling/DrillingConsts.cs` (lengths, ranges, `enum DrillingClass { IntangibleDrilling = 1, TangibleDrilling = 2, IntangibleCompletion = 3, TangibleCompletion = 4 }`); `src/...Domain/Drilling/DrillingOperation.cs`; `src/...Application.Contracts/Drilling/DrillingOperationDtos.cs`; `src/...Application/Drilling/DrillingOperationsAppService.cs`
- Modify: `ExpenseItem` (`DrillingClass? DrillingClass`), its DTOs and `JobCostListsAppService`; DbContext (`WsDrillingOperations`, unique name per tenant); `DefaultListsDataSeedContributor` (the design's twenty-one names, codes 01 to 21, only when the tenant has none); error codes; `en.json`; guards; routes
- Create: migration `AddDrillingOperations`
- Test: `test/...Tenancy.Tests/Drilling/DrillingOperationsTests.cs`

**Interfaces — Produces:**
```csharp
public class DrillingOperation : AuditedAggregateRoot<Guid>, IMultiTenant { string Name; string? Code; bool IsActive; int SortOrder; void Set(string name, string? code); }
public interface IDrillingOperationsAppService {   // /api/app/drilling-operations; read needs Wells, change needs Setup
    Task<ListResultDto<DrillingOperationDto>> GetListAsync();   // each with InUse
    Task<DrillingOperationDto> CreateAsync(SaveDrillingOperationDto input);
    Task<DrillingOperationDto> UpdateAsync(Guid id, SaveDrillingOperationDto input);
    Task DeleteAsync(Guid id);
}
```
Codes: `DuplicateOperationName`, `OperationInUse` (wired to time lines in Task 4; until then never in use).

- [ ] **Step 1: Write the failing tests:** `A_new_tenant_has_the_default_operations`; `A_name_is_unique_whatever_its_case`; `Setup_is_needed_to_change_and_Wells_to_read`; `An_expense_item_keeps_its_drilling_class_and_may_have_none`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DrillingOperationsTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** migration, `Open` guard entries, route pins.
- [ ] **Step 4: Run** the filter plus `EveryServiceMethod`, `ApiRoutes` and `JobCostLists`. Expected: PASS.
- [ ] **Step 5: Commit** "Drilling operations list and drilling class".

### Task 3: The drilling job and the wellbore's dates

**Files:**
- Create: `src/...Domain/Drilling/DrillingJob.cs`
- Modify: `WellEventCategory` (`Drilling = 4`); `WellEventManager` (category rules below; `DeleteAsync` removes the job); `WellEventValues` and `SaveWellEventDto`/`WellEventDetailDto` (optional `DrillingJobValues? Drilling` / `DrillingJobDto? Drilling`); `WellEventsAppService`; `Wellbore` (`DateOnly? SpudDate`, `DateOnly? TotalDepthDate`, `decimal? ProposedDepth`) with its DTOs and service; `WellDetailCleaner`; DbContext (`WsDrillingJobs`, unique event); allocation's and the downtime reports' event queries (exclude Drilling explicitly even though it has no interval); error codes; `en.json`
- Create: migration `AddDrillingJobs`
- Test: `test/...Tenancy.Tests/Drilling/DrillingJobTests.cs`

**Interfaces — Produces:**
```csharp
public record DrillingJobValues(Guid WellboreId, string? Rig, string? Supervisor, decimal? ProposedDepth);
public class DrillingJob : Entity<Guid>, IMultiTenant { Guid WellEventId; Guid WellId; Guid WellboreId; string? Rig; string? Supervisor; decimal? ProposedDepth; }
// WellEventManager.CreateAsync / UpdateAsync take values.Drilling; for a Drilling event it is required
public class DrillingJobDto { Guid WellboreId; string? WellboreName; string? Rig; string? Supervisor; decimal? ProposedDepth; DateOnly? SpudDate; DateOnly? TotalDepthDate; }
```
Codes: `WellboreRequired`, `UnknownWellbore`, `DownTimeNotAllowed`, `CategoryFixed`, `OutOfRange`, `TooFine`.

- [ ] **Step 1: Write the failing tests:** `A_drilling_event_needs_a_wellbore_of_its_own_well` (none → `WellboreRequired`; another well's → `UnknownWellbore`); `A_drilling_event_refuses_a_down_time_a_reason_and_failure_fields`; `A_workover_sent_drilling_values_ignores_them`; `A_drilling_event_starts_as_capital_when_no_class_is_sent`; `Field_entry_cannot_mark_a_drilling_event_back_on_or_edit_it`; `A_drilling_job_on_a_producing_well_leaves_its_allocation_alone` (compare stored allocation before and after); `The_events_list_shows_a_drilling_job_with_no_down_time`; `A_wellbore_keeps_its_spud_and_td_dates`; `Deleting_the_event_the_wellbore_or_the_well_removes_the_job`; a limited user gets not found.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DrillingJobTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** and add the migration. `CategoryFixed` is declared here and enforced in Task 4 once records exist.
- [ ] **Step 4: Run** the filter plus `WellEvent`, `Downtime`, `Allocation`, `EveryServiceMethod`. Expected: PASS.
- [ ] **Step 5: Commit** "Drilling jobs and wellbore dates".

### Task 4: Drilling days, the time log and bits

**Files:**
- Create: `src/...Domain/Drilling/DrillingDay.cs` (with `DrillingTimeLine`), `DrillBit.cs` (with `BitRun`), `DrillingManager.cs`, `DrillingReader.cs`; `src/...Application.Contracts/Drilling/DrillingDtos.cs`; `src/...Application/Drilling/DrillingAppService.cs`
- Modify: `WellEventManager.RemoveDayAsync`/`DeleteAsync` (remove drilling records with the day and the job, under the same `mayRemoveCosts` confirmation flag renamed in meaning only: the flag stays), category change check (`CategoryFixed`), `WellDetailCleaner`, `DrillingOperationsAppService` (`InUse`, `OperationInUse`), DbContext (`WsDrillingDays` unique event day; `WsDrillingTimeLines` unique day + end; `WsDrillBits` unique job + number; `WsBitRuns` unique bit + day), error codes, `en.json`, guards (`"drillingDay"`, `"bit"`, `"bitRun"`, `"timeLine"` ids seeded in the guard's world), routes
- Create: migration `AddDrillingDays`
- Test: `test/...Tenancy.Tests/Drilling/DrillingTestBase.cs`, `DrillingDayTests.cs`, `TimeLogTests.cs`, `DrillBitTests.cs`

**Interfaces — Produces:**
```csharp
public record DrillingDayValues(TimeOnly StartTime, decimal? Depth, decimal? TrueVerticalDepth, string? PresentOperations,
    string? MudType, decimal? MudWeight, decimal? Viscosity, decimal? PlasticViscosity, decimal? YieldPoint,
    decimal? WaterLoss, decimal? Chlorides, decimal? Solids, string? Comments);
public record TimeLineValues(TimeOnly To, Guid OperationId, string? Description, decimal? Depth);
public record BitValues(int Number, decimal? Size, string? Make, string? Type, string? SerialNumber, decimal? DepthIn, decimal? DepthOut, string? Comments);
public record BitRunValues(Guid BitId, decimal? Hours, decimal? Feet, decimal? WeightOnBit, int? RotaryRpm, int? MotorRpm);
public class DrillingManager : DomainService {
    Task<DrillingDay> SetDayAsync(WellEvent job, WellEventDay day, DrillingDayValues values);      // creates on first save; checks StartChangeFits
    Task<DrillingTimeLine> SetLineAsync(DrillingDay day, Guid? lineId, TimeLineValues values);    // then writes the event day's Hours
    Task RemoveLineAsync(DrillingDay day, Guid lineId);
    Task<DrillBit> SetBitAsync(DrillingJob job, Guid? bitId, BitValues values);
    Task RemoveBitAsync(DrillBit bit);                                                             // removes its runs
    Task<BitRun> SetRunAsync(DrillingDay day, Guid? runId, BitRunValues values);                   // the bit must be the job's
    Task RemoveRunAsync(BitRun run);
    Task<bool> HasRecordsAsync(Guid wellEventId);
}
public class DrillingReader : DomainService {   // for the service and the reports; no permission checks inside
    Task<DrillingJobData> OfEventAsync(Guid wellEventId);                 // job, days in date order with lines and runs, bits
    Task<List<DrillingJobData>> OfWellsAsync(IReadOnlyCollection<Guid> wellIds, DateOnly from, DateOnly to); // jobs with a day in the range
}
public interface IDrillingAppService {   // /api/app/drilling; id is the event's unless said
    Task<DrillingJobPageDto> GetAsync(Guid id);                              // days (number, date, depth, made, present operations, mud weight, hours, Cost?, CostToDate?), chart points, bits with totals and Mismatch, CostsByClass?
    Task<DrillingDayPageDto> GetDayAsync(Guid id, Guid dayId);               // figures, mud, lines (From, To, IsNextDay, Hours, operation), runs with to-date figures, previous and next day ids, CostsToday?, CostToDate?
    Task<DrillingDayPageDto> SetDayAsync(Guid id, Guid dayId, SaveDrillingDayDto input);
    Task<DrillingDayPageDto> AddLineAsync(Guid id, Guid dayId, SaveTimeLineDto input);
    Task<DrillingDayPageDto> UpdateLineAsync(Guid id, Guid lineId, SaveTimeLineDto input);
    Task<DrillingDayPageDto> DeleteLineAsync(Guid id, Guid lineId);
    Task<DrillingJobPageDto> AddBitAsync(Guid id, SaveBitDto input);
    Task<DrillingJobPageDto> UpdateBitAsync(Guid id, Guid bitId, SaveBitDto input);
    Task<DrillingJobPageDto> DeleteBitAsync(Guid id, Guid bitId);
    Task<DrillingDayPageDto> AddRunAsync(Guid id, Guid dayId, SaveBitRunDto input);
    Task<DrillingDayPageDto> UpdateRunAsync(Guid id, Guid runId, SaveBitRunDto input);
    Task<DrillingDayPageDto> DeleteRunAsync(Guid id, Guid runId);
}
```
The cost members (`Cost`, `CostToDate`, `CostsToday`, `CostsByClass`) are null unless the caller holds Job costs; they come from `JobCostManager.OfEventAsync` and the expense items' `DrillingClass` (null class → "No class"). Second ids follow the routing rule: action name, then the id in the path.

Codes: `NotADrillingEvent`, `SameEndTime`, `PastTheDay`, `UnknownOperation`, `InactiveOperation` (refused for a new line or a changed operation only), `DuplicateBitNumber`, `OutBeforeIn`, `BitAlreadyRanThatDay`, `OutOfRange`, `TooFine`.

- [ ] **Step 1: Write `DrillingTestBase`** (a tenant with basics, a well, a Drilling event with three days and the default operations; helpers `LineAsync(day, "14:30", "Drilling")`, `PageAsync()`, `DayAsync(n)`) and the failing tests.
  - `DrillingDayTests`: `A_day_keeps_its_figures_and_mud_check`; `A_day_of_a_workover_refuses_drilling_figures` (`NotADrillingEvent`); `Figures_are_checked` (depth 40,000.1, mud weight 25.01, three decimals on depth); `Made_today_and_day_numbers_follow_date_order_when_a_day_is_added_in_between`; `Removing_a_day_removes_its_drilling_records`; `An_event_with_drilling_records_cannot_change_category`; `Without_job_costs_no_amount_is_in_the_answer` and `With_job_costs_the_days_carry_cost_and_cost_to_date_and_costs_by_class` (two classes and one item with none); a limited user and ids by hand (a day of another event; another well's event).
  - `TimeLogTests`: the Task 1 day keyed line by line gives the same hours and `IsNextDay`, and the event day's Hours is 24.0 in a fresh unit of work; `Lines_sent_out_of_order_are_kept_in_order`; `Two_lines_cannot_end_together`; `A_time_off_the_quarter_hour_is_refused`; `Changing_the_start_is_refused_when_a_line_would_leave_the_day`; `Deleting_the_last_line_leaves_the_days_hours`; `An_inactive_operation_cannot_be_picked_but_stays_on_old_lines`; `An_operation_in_use_cannot_be_deleted`.
  - `DrillBitTests`: `A_bit_number_is_unique_in_its_job`; `Out_before_in_is_refused`; `A_bit_runs_once_a_day`; `A_run_needs_a_bit_of_the_same_job`; `Totals_and_to_date_figures_sum_runs_in_date_order`; `A_mismatch_with_the_depths_is_reported_not_refused`; `Deleting_a_bit_removes_its_runs`; Edit wells is needed to change.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~Drilling`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** migration, guard tables and ids, route pins.
- [ ] **Step 4: Run** the filter plus `WellEvent`, `JobCost`, `EveryServiceMethod`, `ApiRoutes`. Expected: PASS.
- [ ] **Step 5: Commit** "Drilling days, time log and bits".

### Task 5: Screens

**Files:**
- Create: `react/src/features/wells/events/drilling/{api.ts, format.ts, testData.ts, DrillingJobCards.tsx, DepthChart.tsx, BitsCard.tsx, BitDialog.tsx, DrillingDayPage.tsx, DrillingDayDialog.tsx, TimeLogCard.tsx, TimeLineDialog.tsx, BitRunsCard.tsx, BitRunDialog.tsx}` with tests beside them; `react/src/features/setup/{drillingOperations.ts, DrillingOperationsPage.tsx}`
- Modify: `EventDialog.tsx` (Drilling fields shown, down time and failure fields hidden, class starts at Capital); `EventPage.tsx` (for Drilling: the job's facts, Daily reports table in place of the plain day list, chart, bits, then the Costs card); `EventsTab.tsx` labels; `costs/CostsCard.tsx` (the By expense item / By class switch, only when the event is Drilling); `ExpenseItemsPage.tsx` (Drilling class picker); the wellbore card and dialog (Spud, Reached TD on, Proposed depth); `SetupLayout.tsx`; `router.tsx` (`events/$eventId/days/$dayId`, `/setup/drilling-operations`); `test/render.tsx`; `lib/api/errors.ts` field mapping; print styles for the day page
- Test: the new test files, and additions to `EventDialog`/`EventPage`/`CostsCard`/`ExpenseItemsPage` tests

- [ ] **Step 1: Write the failing tests.** Job page: the Daily reports rows of the mockup's first three days, with no Cost columns without Job costs; a day's number links to the day page; the chart has one point a day and the proposed-depth line; bits table with a mismatch note. Day page: heading "Report 5 · Mar 6, 2026"; time log rows with From, To, "next day" and hours, total 24.00; adding a line posts the clock time and shows the server's answer; a refused line shows its sentence in the dialog; Previous and Next move between days; no Costs today card without Job costs; no buttons without Edit wells. Event dialog: choosing Drilling shows Wellbore (the only wellbore already chosen), Rig, Supervisor, Proposed depth and hides Down from, Back on, Reason and the failure fields; a workover's dialog is as before. Costs card: the switch appears only on a drilling job and shows the class totals. Setup page: list, add, edit, inactive badge, in-use delete refused. Expense item dialog saves a class and "None".
- [ ] **Step 2: Run** `npm test -- drilling setup/Drilling events`. Expected: FAIL, modules missing.
- [ ] **Step 3: Implement.** The chart follows the Production tab's chart component with the depth axis reversed.
- [ ] **Step 4: Run** `npm test`, `npx tsc -b`, then `git checkout react/tsconfig.tsbuildinfo`. Expected: all pass, no type errors.
- [ ] **Step 5: Look at it:** screenshots of the job page, the day page and the day page's print layout from rendered HTML; compare with the mockups; fix what is off.
- [ ] **Step 6: Commit** "Drilling screens".

### Task 6: Reports

**Files:**
- Create: `src/...Application/Reports/Drilling/DrillingReports.cs`
- Modify: `ReportGroup` (`Drilling = 7`), its label in `en.json` and React `reports/api.ts`/`ReportsPage.tsx`; `EveryReportTests` and `ReportTestBase.SeedEverythingAsync` (a drilling job with two days, lines, a bit and a run)
- Test: `test/...Tenancy.Tests/Reports/DrillingReportsTests.cs`

Reports (each needs Reports and Wells, takes a date range and the well filters, reads through `DrillingReader.OfWellsAsync` with visible wells only):
- `drilling-days`: Well, Job, Day, Date, From spud, Depth, TVD, Made, Hours, Mud wt, Viscosity, Present operations. A day is listed when its date is in the range; made today and day number still count the job's days outside it.
- `drilling-time-by-operation`: option `by` = `job` (default; grouped by job, Operation, Hours, Of the job with a `PercentOf` total) or `all` (one line an operation across the jobs). Hours are of lines on days in the range.
- `bit-record`: Well, Job, No., Size, Make, Type, Serial number, In, Out, Feet, Hours, ft/h, WOB, RPM (WOB and RPM are averages over runs that have them). A bit is listed when its job has a day in the range; its totals are of all its runs.

- [ ] **Step 1: Write the failing tests:** each report's rows for a seeded job agree with `IDrillingAppService.GetAsync` for the same job; `Made_today_counts_a_day_before_the_range`; `Percent_of_the_job_totals_100_and_comes_from_sums`; `Across_all_jobs_adds_two_jobs_operations`; `A_limited_user_sees_only_their_wells_jobs`; `No_report_in_the_group_has_a_money_column`; the list shows forty-four reports and a Drilling group.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DrillingReports`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter plus `EveryReport`, `ReportEngine`, and `npm test -- reports`. Expected: PASS.
- [ ] **Step 5: Commit** "Drilling reports".

### Task 7: Demo data

**Files:**
- Create: `src/...Domain/DemoData/DemoDrillingPlan.cs`, `DemoDrillingPlanBuilder.cs`, `DemoDrillingLoader.cs`
- Modify: `IDemoDataAppService` (`CanAddDrilling`, `AddDrillingAsync` → `POST /api/app/demo-data/drilling`), `DemoDataAppService`, error code `DrillingAlreadyLoaded`, `en.json`, React `demo-data/api.ts` and `DemoDataPage.tsx`, routes
- Test: `test/...Domain.Tests/DemoData/DemoDrillingPlanBuilderTests.cs`, `test/...Tenancy.Tests/DemoData/DemoDrillingTests.cs`, `DemoDataPage.test.tsx`

- [ ] **Step 1: Write the failing tests.** Builder (pure, seeded): two jobs of nine to twelve days; every day's log ends at 1,440 on quarter hours with no repeats; depths never fall and end at the proposed depth; two or three bits whose runs' feet equal depth out less depth in; every amount has at most two decimals. Loader: the two wells get a job each, spud and TD dates on the wellbore, an AFE and cost lines only when the tenant has expense items; a second press is refused; nothing is written when there are no demo wells; the job's dates end before the well's first allocated day.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DemoDrilling`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.** All names are invented in the builder.
- [ ] **Step 4: Run** the filter plus `DemoData`, `ApiRoutes`, and `npm test -- DemoData`. Expected: PASS.
- [ ] **Step 5: Commit** "Demo drilling jobs".

### Task 8: Guide and wrap-up

**Files:**
- Modify: `docs/operations/first-run.md` (step 22: add the demo drilling jobs, open one, key a time-log line past midnight, print a day, run the three reports, check a user without Job costs sees no amounts); the parent design's stage table (row 12) and open items (run time looked at and found empty; bottom-hole assemblies, jets and grading left out); the stage 12 design ("As built"); `docs/mockups/stage-12/README.md` ("What was built differently")

- [ ] **Step 1: Write the docs.**
- [ ] **Step 2: Check** `dotnet ef migrations has-pending-model-changes` (Expected: no changes) and search the repository, outside `.git`, for the research database's name (Expected: nothing).
- [ ] **Step 3: Run everything alone, with no file edited meanwhile:** `dotnet test` (Expected: all pass), then `npm test`, `npx tsc -b`, `npm run build` (Expected: all pass).
- [ ] **Step 4: Commit** "Stage 12 guide and notes".
