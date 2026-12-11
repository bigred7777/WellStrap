# Stage 14: Pumping Units and Their Inspections Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A dated pumping unit and motor on a completion, dated inspections of it with twelve graded parts, an expected speed and a due date worked out from them, a Pumping unit tab on the well, and three reports.

**Architecture:** Two stored records. `PumpingUnit` belongs to a completion and carries the nameplate, motor, drive and four counterweight lines as columns; `PumpingUnitInspection` belongs to a unit. A pure `PumpingUnitRules` holds every calculation (designation, expected speed, due date, worst grade, overlap) so the tab and the reports cannot differ. A `PumpingUnitManager` enforces the rules on save. One app service scoped by well; one tenant setting for the interval.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-11-wellstrap-stage-14-pumping-units-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository, and no file or commit names it. Makers, models and sizes in tests, demo data and mockups are made up.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- No new permission and no change to `StarterRoles`. See: Wells and access to the well. Unit add, change, take off, delete: `Wells.Edit`. Inspection add or change: `Wells.Edit` or `Wells.FieldEntry`. Inspection delete: `Wells.Edit`. Interval: `Setup`. Reports: `Reports`.
- One unit of a completion at a time: two units' days (set on to taken off, open-ended while it stands) may not share a day. Taken off is on or after set on.
- An inspection's date lies within its unit's days, is not in the future, and is unique for the unit.
- Stroke lengths offered: up to six, each above 0 and at most 400 inches, stored ascending without repeats. The stroke in use must be one of them when any are given.
- Designation: when it holds three hyphen-separated whole numbers after its letters (`C-228D-213-86`, `M-320D-256-120`), torque, structure and maximum stroke are taken from it only where the saved value is empty. Otherwise nothing is taken.
- Expected strokes per minute = motor rpm × motor sheave ÷ (unit sheave × gear ratio), to one decimal, only when all four are above zero. Never stored.
- Grades: `NotChecked = 0, Good = 1, Fair = 2, Poor = 3`, for twelve fixed parts in this order: Brake, Base and tie-downs, Structure and bolts, Alignment and level, Bridle and polished rod, Saddle bearing, Tail bearing, Wrist pins, Gearbox seals, Gearbox oil, Belts and sheaves, Guards and ladder. Worst = Poor if any, else Fair if any, else Good if any, else none.
- Due = last inspection date + interval months, or set-on date + interval when never inspected. A unit taken off is never due. Overdue when due is before today. Interval: tenant setting, whole months 1 to 60, default 12.
- Nothing in this stage reads or writes production, status, allocation or events.
- Error codes `WellStrap:PumpingUnit:<Rule>` with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests` (fifty reports).
- An upgrade adds two tables and one setting and changes no existing row and no role.
- Tests first; each watched failing before its code. A later request's view is read in a fresh unit of work.

## Review Focus

1. Dates at the edges: a unit taken off and another set on the same day (refused) and the next day (allowed); changing set-on or taken-off so an existing inspection falls outside (refused); an open unit when an earlier closed one exists; a completion's two units entered out of order.
2. A limited user: no unit, inspection, suggestion or report line from a well outside access; a unit or inspection id of another well passed to a method.
3. A field-entry user: can add and change an inspection, cannot change, take off or delete a unit, cannot delete an inspection.
4. Deletion: a well, a completion and a unit each take what hangs under them; nothing is orphaned.
5. Empty and odd inputs: a unit with nothing but a set-on date; a designation with two numbers or none; zero gear ratio or sheave; an inspection with every part not checked; an interval change moving units in and out of due.

---

### Task 1: Pumping unit rules

**Files:**
- Create: `src/...Domain.Shared/PumpingUnits/PumpingUnitConsts.cs`, `src/...Domain/PumpingUnits/PumpingUnitRules.cs`
- Test: `test/...Domain.Tests/PumpingUnits/PumpingUnitRulesTests.cs`

**Interfaces — Produces:**
```csharp
// Domain.Shared, namespace WellheadDynamics.WellStrap.PumpingUnits
public enum PartGrade { NotChecked = 0, Good = 1, Fair = 2, Poor = 3 }
public enum PumpingUnitPart { Brake = 0, Base = 1, Structure = 2, Alignment = 3, Bridle = 4, SaddleBearing = 5, TailBearing = 6, WristPins = 7, GearboxSeals = 8, GearboxOil = 9, Belts = 10, Guards = 11 }
public enum UnitRotation { Clockwise = 1, CounterClockwise = 2 }
public enum Counterbalance { Crank = 1, Beam = 2, Air = 3 }
public enum MotorKind { Electric = 1, GasEngine = 2 }
public enum RunningMode { Hand = 1, Off = 2, Auto = 3 }
public static class PumpingUnitConsts { PartCount = 12; MaxStrokes = 6; MaxStrokeInches = 400; MaxNameLength = 60; MaxDesignationLength = 40; MaxSerialLength = 40; MaxWeightLength = 40; MaxCommentsLength = 1000; MinIntervalMonths = 1; MaxIntervalMonths = 60; DefaultIntervalMonths = 12; string PartName(PumpingUnitPart) }

// Domain
public static class PumpingUnitRules
{
    public static (decimal Torque, decimal Structure, decimal Stroke)? Ratings(string? designation);
    public static decimal? ExpectedSpm(decimal? motorRpm, decimal? motorSheave, decimal? unitSheave, decimal? gearRatio);
    public static IReadOnlyList<decimal> Strokes(IEnumerable<decimal> offered);        // ascending, distinct; throws nothing
    public static bool SharesADay(DateOnly setOn, DateOnly? takenOff, DateOnly otherSetOn, DateOnly? otherTakenOff);
    public static bool Stood(DateOnly setOn, DateOnly? takenOff, DateOnly date);
    public static PartGrade? Worst(IReadOnlyList<PartGrade> grades);                  // null when none graded
    public static DateOnly? Due(DateOnly setOn, DateOnly? takenOff, DateOnly? lastInspection, int intervalMonths);
    public static int? DaysOverdue(DateOnly? due, DateOnly today);                    // null when not overdue
    public static string Found(IReadOnlyList<PartGrade> grades);                      // "Tail bearing (Poor) · Brake (Fair)", Poor first, then part order
}
```

- [ ] **Step 1: Write the failing tests** — `PumpingUnitRulesTests`:
  - `Ratings`: `"C-228D-213-86"` → (228, 213, 86); `"M-320D-256-120"` → (320, 256, 120); `" c-114d-143-64 "` → (114, 143, 64); `"C-228-213"`, `"Mark II"`, `""`, `null` → null.
  - `ExpectedSpm(1170, 7.5, 36, 28.9)` → 8.4; any of the four null or 0 → null.
  - `Strokes([86, 54, 64, 54])` → [54, 64, 86].
  - `SharesADay`: (Jan 1, Mar 3) with (Mar 3, null) → true; with (Mar 4, null) → false; two open units → true; (Mar 4, null) with (Jan 1, Mar 3) → false.
  - `Worst`: all NotChecked → null; one Good → Good; Good and Fair → Fair; any Poor → Poor.
  - `Due`: (set Mar 4 2019, none, last Jan 18 2026, 12) → Jan 18 2027; never inspected → Mar 4 2020; taken off → null; Jan 31 + 1 month → Feb 28.
  - `DaysOverdue`: due yesterday → 1; due today → null; null → null.
  - `Found`: TailBearing Poor, Brake Fair, rest Good → `"Tail bearing (Poor) · Brake (Fair)"`; none → `""`.
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter FullyQualifiedName~PumpingUnitRules` — Expected: FAIL to compile, types not found.
- [ ] **Step 3: Implement** the consts and `PumpingUnitRules`.
- [ ] **Step 4: Run** the same filter — Expected: PASS.
- [ ] **Step 5: Commit** "Pumping unit rules".

### Task 2: Records and manager

**Files:**
- Create: `src/...Domain/PumpingUnits/PumpingUnit.cs` (with `PumpingUnitValues`, `CounterweightValues`), `PumpingUnitInspection.cs` (with `InspectionValues`), `PumpingUnitManager.cs`
- Modify: `WellStrapDbContext.cs`, `WellStrapDomainErrorCodes.cs`, `en.json`, `Domain/Wells/Detail/WellDetailCleaner.cs`, `WellStrapSettings.cs`, `WellStrapSettingDefinitionProvider.cs`
- Migration: `AddPumpingUnits`
- Test: `test/...Tenancy.Tests/PumpingUnits/PumpingUnitManagerTests.cs`

**Interfaces — Consumes:** Task 1. **Produces:**
```csharp
public record CounterweightValues(string? Main, string? Auxiliary, decimal? FromEnd);   // four of them: LeadLeft, LeadRight, LagLeft, LagRight
public record PumpingUnitValues(DateOnly SetOn, DateOnly? TakenOff, string? Maker, string? Type, string? Designation, decimal? PeakTorque, decimal? StructureRating,
    decimal? MaxStroke, IReadOnlyList<decimal> Strokes, decimal? StrokeInUse, decimal? GearRatio, UnitRotation? Rotation, Counterbalance? Counterbalance,
    string? SerialNumber, string? GearboxSerial, int? YearBuilt, IReadOnlyList<CounterweightValues> Counterweights /* 4, in position order */,
    MotorKind? MotorKind, string? MotorMaker, decimal? Horsepower, decimal? MotorRpm, string? MotorFrame, string? MotorSerial, decimal? MotorSheave,
    decimal? UnitSheave, int? BeltCount, string? BeltSize, string? Comments);
public class PumpingUnit : FullAuditedAggregateRoot<Guid>, IMultiTenant { WellId; CompletionId; …the values; IReadOnlyList<decimal> Strokes }
public record InspectionValues(DateOnly Date, string? InspectedBy, string? Company, decimal? StrokesPerMinute, decimal? StrokeLength, RunningMode? Running,
    decimal? RunTimePercent, IReadOnlyList<PartGrade> Grades /* 12 */, bool GearOilNeedsChanging, string? Comments);
public class PumpingUnitInspection : AuditedAggregateRoot<Guid>, IMultiTenant { UnitId; WellId; …; IReadOnlyList<PartGrade> Grades }   // stored as a 12-digit string
public class PumpingUnitManager : DomainService
{
    Task<PumpingUnit> CreateAsync(Well well, Guid completionId, PumpingUnitValues values);
    Task ChangeAsync(PumpingUnit unit, PumpingUnitValues values);
    Task TakeOffAsync(PumpingUnit unit, DateOnly takenOff);
    Task DeleteAsync(PumpingUnit unit);                                  // with its inspections
    Task<PumpingUnitInspection> AddInspectionAsync(PumpingUnit unit, InspectionValues values);
    Task ChangeInspectionAsync(PumpingUnit unit, PumpingUnitInspection inspection, InspectionValues values);
}
```
Error codes (`WellStrap:PumpingUnit:`): `CompletionNotOfWell`, `TakenOffBeforeSetOn`, `AnotherUnitStands` (data `Maker`, `SetOn`), `TooManyStrokes`, `StrokeOutOfRange`, `StrokeNotOffered`, `NegativeFigure` (data `Field`), `FigureTooLarge` (data `Field`), `YearOutOfRange`, `InspectionOutsideUnit`, `InspectionInFuture`, `InspectionDateTaken`, `PercentOutOfRange`, `WrongGradeCount`, `InspectionsOutside` (changing a unit's dates would strand inspections; data `Count`), `IntervalOutOfRange`.
Setting: `WellStrapSettings.PumpingUnitIntervalMonths`, default `"12"`.
Tables `WsPumpingUnits` (index TenantId+CompletionId+SetOn; FKs to well and completion, restrict) and `WsPumpingUnitInspections` (unique TenantId+UnitId+Date; FK to unit, restrict). Decimals precision (9,2); gear ratio (7,3).

- [ ] **Step 1: Write the failing tests** — `PumpingUnitManagerTests : AccessTestBase`, each in its own tenant, through the manager and repositories:
  - `A_unit_with_only_a_set_on_date_is_kept_and_text_is_trimmed`.
  - `The_designation_fills_the_three_ratings_only_where_they_are_empty` (empty → filled; torque typed 200 → kept 200, the other two filled; `"Mark II"` → none).
  - `Strokes_are_kept_in_order_and_the_one_in_use_must_be_one_of_them` (seven → `TooManyStrokes`; 0 and 401 → `StrokeOutOfRange`; in use 70 of [54, 64] → `StrokeNotOffered`; in use with none offered → kept).
  - `Two_units_of_a_completion_cannot_stand_on_the_same_day` (open + open → `AnotherUnitStands`; take off Mar 3 then set Mar 3 → refused, Mar 4 → kept; an earlier closed unit entered after the open one → kept; changing a unit ignores itself; a unit of the well's other completion is not in the way).
  - `Taken_off_is_on_or_after_set_on_and_cannot_strand_an_inspection` (`TakenOffBeforeSetOn`; inspection on Jun 1, take off May 31 → `InspectionsOutside`; move set-on after it → `InspectionsOutside`).
  - `An_inspection_is_within_its_units_days_not_in_the_future_and_one_for_a_date` (`InspectionOutsideUnit`, `InspectionInFuture`, `InspectionDateTaken`; changing one to its own date is fine).
  - `Grades_are_twelve_and_come_back_as_given` (eleven → `WrongGradeCount`; percent 101 and −1 → `PercentOutOfRange`).
  - `Figures_cannot_be_negative_or_absurd` (gear ratio −1 → `NegativeFigure`; rpm 100000 → `FigureTooLarge`; year 1800 and next year + 1 → `YearOutOfRange`).
  - `A_completion_of_another_well_is_refused` (`CompletionNotOfWell`).
  - `Deleting_a_unit_takes_its_inspections_and_deleting_a_well_or_completion_takes_its_units` (through `WellDetailCleaner` and the wells service's delete).
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~PumpingUnitManager` — Expected: FAIL to compile.
- [ ] **Step 3: Implement** entities, manager, mapping, error codes and sentences, cleaner, setting; add the migration with `dotnet ef migrations add AddPumpingUnits --project src/WellheadDynamics.WellStrap.EntityFrameworkCore --startup-project src/WellheadDynamics.WellStrap.DbMigrator`.
- [ ] **Step 4: Run** the filter, plus `FullyQualifiedName~WellsAppService|FullyQualifiedName~WellDetail` — Expected: PASS.
- [ ] **Step 5: Commit** "Pumping unit records".

### Task 3: The service

**Files:**
- Create: `src/...Application.Contracts/PumpingUnits/PumpingUnitDtos.cs` (DTOs and `IPumpingUnitsAppService`), `src/...Application/PumpingUnits/PumpingUnitsAppService.cs`
- Modify: `test/...Tenancy.Tests/Access/EveryServiceMethodTests.cs`, `test/...HttpApi.Host.Tests/ApiRoutesTests.cs`
- Test: `test/...Tenancy.Tests/PumpingUnits/PumpingUnitsAppServiceTests.cs`, `PumpingUnitsAccessTests.cs`

**Interfaces — Consumes:** Tasks 1–2, `AccessScope`. **Produces:**
```csharp
public class SavePumpingUnitDto { Guid CompletionId; …PumpingUnitValues' fields; List<decimal> Strokes; List<CounterweightDto> Counterweights }
public class TakeOffDto { DateOnly TakenOff }
public class SaveInspectionDto { …InspectionValues' fields; List<PartGrade> Grades }
public class InspectionDto : SaveInspectionDto { Guid Id; PartGrade? Worst; string Found }
public class MeasuredDto { DateOnly Date; decimal? StrokesPerMinute; decimal? StrokeLength }
public class PumpingUnitDto : SavePumpingUnitDto { Guid Id; Guid WellId; decimal? ExpectedSpm; DateOnly? Due; int? DaysOverdue; List<InspectionDto> Inspections /* newest first */ }
public class CompletionUnitsDto { Guid CompletionId; string CompletionName; PumpingUnitDto? Current; List<PumpingUnitDto> Earlier /* newest first */; MeasuredDto? LastTest }
public class WellPumpingUnitsDto { List<CompletionUnitsDto> Completions /* every completion of the well */; int IntervalMonths }
public class PumpingUnitSuggestionsDto { List<string> Makers; List<string> Types; List<string> MotorMakers; List<string> Companies; List<string> Inspectors }
public class PumpingUnitSettingsDto { [Range(1,60)] int IntervalMonths }
public interface IPumpingUnitsAppService : IApplicationService
{
    Task<WellPumpingUnitsDto> GetForWellAsync(Guid wellId);
    Task<WellPumpingUnitsDto> CreateAsync(Guid wellId, SavePumpingUnitDto input);
    Task<WellPumpingUnitsDto> UpdateAsync(Guid id, SavePumpingUnitDto input);
    Task<WellPumpingUnitsDto> TakeOffAsync(Guid id, TakeOffDto input);
    Task<WellPumpingUnitsDto> DeleteAsync(Guid id);
    Task<WellPumpingUnitsDto> AddInspectionAsync(Guid id, SaveInspectionDto input);
    Task<WellPumpingUnitsDto> UpdateInspectionAsync(Guid inspectionId, SaveInspectionDto input);
    Task<WellPumpingUnitsDto> DeleteInspectionAsync(Guid inspectionId);
    Task<PumpingUnitSuggestionsDto> GetSuggestionsAsync();      // from wells the user can see
    Task<PumpingUnitSettingsDto> GetSettingsAsync();
    Task<PumpingUnitSettingsDto> UpdateSettingsAsync(PumpingUnitSettingsDto input);   // Setup
}
```
The current unit of a completion is the one with no taken-off date, else none (a unit taken off is "earlier" even if no other followed). `LastTest` is the completion's latest well test carrying strokes per minute or stroke length. Routes are whatever ABP gives these names; pin them.

- [ ] **Step 1: Write the failing tests**
  - `PumpingUnitsAppServiceTests`: `A_well_with_no_unit_lists_its_completions_with_none`; `A_unit_comes_back_with_its_expected_speed_due_date_and_inspections_newest_first` (1170, 7.5, 36, 28.9 → 8.4; due = last inspection + 12 months; `Worst` and `Found`); `Taking_a_unit_off_moves_it_to_earlier_and_a_new_one_becomes_current`; `The_last_test_that_carries_a_speed_or_stroke_is_shown`; `The_interval_is_the_tenants_and_moves_the_due_date` (set 6 → due moves; 0 and 61 refused; needs Setup); `Suggestions_are_what_has_been_typed_distinct_and_sorted`; `An_inspection_changes_nothing_in_production_or_status` (battery days, allocations and assignments counted before and after).
  - `PumpingUnitsAccessTests`: `Edit_wells_is_needed_for_a_unit` (create, update, take off, delete each refused without it); `Field_entry_can_add_and_change_an_inspection_but_not_delete_it_or_touch_the_unit`; `A_limited_user_cannot_read_or_change_units_of_a_well_outside_access` (every method, by well id, unit id and inspection id); `Suggestions_leave_out_wells_outside_access`; `An_inspection_id_of_another_wells_unit_is_not_found`.
  - Add the routes to `ApiRoutesTests` and the service to `EveryServiceMethodTests` (`GetForWellAsync`, `CreateAsync` → "well"; the rest by a new id kind resolved through the unit or inspection to its well; `GetSuggestionsAsync`, settings → `Open` with the reason).
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "FullyQualifiedName~PumpingUnitsAppService|FullyQualifiedName~PumpingUnitsAccess"` — Expected: FAIL to compile.
- [ ] **Step 3: Implement** the DTOs and service.
- [ ] **Step 4: Run** that filter, `FullyQualifiedName~EveryServiceMethod`, and `dotnet test test/WellheadDynamics.WellStrap.HttpApi.Host.Tests --filter FullyQualifiedName~ApiRoutes` — Expected: PASS.
- [ ] **Step 5: Commit** "Pumping units service".

### Task 4: Reports

**Files:**
- Create: `src/...Application/Reports/Wells/PumpingUnitReports.cs`
- Modify: `test/...Tenancy.Tests/Reports/EveryReportTests.cs` (fifty), `ReportTestBase.cs` (`SeedEverythingAsync` gives each well a unit with an inspection)
- Test: `test/...Tenancy.Tests/Reports/PumpingUnitReportsTests.cs`

**Interfaces — Consumes:** Tasks 1–2, `ReportContext`. **Produces** three reports in `ReportGroup.Wells`, data permission Wells, each row naming its well:
- `pumping-units` (AsOf): well, unit (maker and designation), stroke in use, gear ratio, motor (maker and horsepower, "gas engine" said), expected spm, last inspected, worst, due. Units standing on the date.
- `pumping-unit-inspections` (Range): date, well, unit, by, spm, stroke, running (with percent), worst, found, comments. Newest first. Option `poor`: "Only those with a Poor part".
- `pumping-units-due` (AsOf): well, unit, set on, last inspected, due, days overdue, last worst. Units standing on the date and due on or before it, most overdue first. Inspections after the date are ignored.

- [ ] **Step 1: Write the failing tests** — `PumpingUnitReportsTests : ReportTestBase`: `Pumping_units_lists_what_stands_on_the_date` (a taken-off unit is on an earlier date and not on a later one; expected speed empty without a sheave); `Inspections_are_in_the_range_newest_first_and_can_be_held_to_poor`; `Due_lists_overdue_units_most_overdue_first_and_those_never_inspected` (and none taken off; interval 6 changes the list); `A_limited_user_sees_only_their_wells_in_every_pumping_unit_report`; `The_three_reports_are_in_the_wells_group`. Change the count in `EveryReportTests` to fifty.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~PumpingUnitReports` — Expected: FAIL (unknown report keys).
- [ ] **Step 3: Implement** the three reports and extend `SeedEverythingAsync`.
- [ ] **Step 4: Run** `--filter "FullyQualifiedName~PumpingUnitReports|FullyQualifiedName~EveryReport"` — Expected: PASS.
- [ ] **Step 5: Commit** "Pumping unit reports".

### Task 5: Screens

**Files:**
- Create: `react/src/features/wells/pumping-unit/{api.ts, format.ts, testData.ts, PumpingUnitTab.tsx, UnitDialog.tsx, InspectionDialog.tsx, TakeOffDialog.tsx}` and tests; `react/src/features/setup/PumpingUnitsSettingsPage.tsx` and test
- Modify: `WellLayout.tsx` (tab "Pumping unit" after "Fluid levels"), `routes/router.tsx` (`/wells/$wellId/pumping-unit`, `/setup/pumping-units`), `test/render.tsx`, `SetupLayout.tsx`, `lib/api/errors.ts` (field for each code that has one)

**Interfaces — Consumes:** Task 3's routes and DTOs.

- [ ] **Step 1: Write the failing tests**
  - `PumpingUnitTab.test.tsx`: shows the current unit's three cards, the four speed figures and the Due badge (red and "Overdue" when overdue); a completion with none offers "Add a pumping unit"; lists inspections with worst grade and what was found; earlier units are listed closed and open to their inspections; a well with two completions shows a section for each; without Edit wells there is no Edit, Take off or Add unit, and with only Field entry "Add an inspection" is there.
  - `UnitDialog.test.tsx`: sends exactly the DTO (strokes typed "54, 64, 86" as numbers; empty counterweight lines as nulls); typing a designation fills the three ratings only when empty; expected speed shows as typed; stroke in use is a picker of the strokes offered; a refusal shows beside its field; maker offers suggestions.
  - `InspectionDialog.test.tsx`: twelve rows of four choices, all Not checked to start; "Mark the rest Good" leaves Fair and Poor alone; sends twelve grades in order; edits an existing one; delete only with Edit wells, after asking.
  - `TakeOffDialog.test.tsx`: sends the date; with "Start a new unit from this one's motor and drive" opens the unit dialog with those fields filled and set-on the day after.
  - `PumpingUnitsSettingsPage.test.tsx`: shows and saves the interval; refusal shown.
- [ ] **Step 2: Run** `cd react && npx vitest run src/features/wells/pumping-unit src/features/setup/PumpingUnitsSettingsPage.test.tsx` — Expected: FAIL, modules not found.
- [ ] **Step 3: Implement** the screens to the mockups.
- [ ] **Step 4: Run** `npm test`, `npx tsc -b`, `npm run build` — Expected: all pass. `git checkout react/tsconfig.tsbuildinfo`.
- [ ] **Step 5: Look at it** — dump the tab and both dialogs to HTML with the built CSS and screenshot them with headless Chrome; compare with `docs/mockups/stage-14/images/`; fix what is off; delete the temporary test.
- [ ] **Step 6: Commit** "Pumping unit screens".

### Task 6: Demo data

**Files:**
- Create: `src/...Domain/DemoData/{DemoPumpingUnitPlan.cs, DemoPumpingUnitLoader.cs}`
- Modify: `DemoDataAppService.cs`, `IDemoDataAppService.cs` (+`AddPumpingUnitsAsync`, `CanAddPumpingUnits`), `ApiRoutesTests.cs`, `react/src/features/demo-data/{api.ts, DemoDataPage.tsx}` and test
- Test: `test/...Tenancy.Tests/DemoData/DemoPumpingUnitTests.cs`

**Interfaces — Produces:** `POST /api/app/demo-data/pumping-units`; refused with the existing `NoDemoWells` and `AlreadyLoaded`-style codes as the drilling button is. About a third of demo wells (every third by name) get one unit on their first completion, set on at the completion's first assignment date, from a made-up list of four makers and five sizes whose designations parse; one to three inspections a year apart ending within the last eighteen months; roughly one in six has a Fair or Poor part; some are overdue at the default interval. Generated from a seeded random by well order, so a load is the same each time.

- [ ] **Step 1: Write the failing tests** — `DemoPumpingUnitTests`: `A_full_demo_load_gives_a_third_of_the_wells_a_unit_with_inspections_and_some_are_due` (one load: counts, every designation parses, every inspection inside its unit, at least one Poor or Fair and at least one overdue, `CanAddPumpingUnits` false, a second press refused and nothing added); `With_no_demo_wells_it_is_refused`. `DemoDataPage.test.tsx`: the button, its busy state, the green note with a link to Reports.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DemoPumpingUnit` — Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter, `FullyQualifiedName~ApiRoutes`, and `npx vitest run src/features/demo-data` — Expected: PASS.
- [ ] **Step 5: Commit** "Demo pumping units".

### Task 7: Guide and wrap-up

**Files:**
- Modify: `docs/operations/first-run.md` (step 24), `docs/superpowers/specs/2026-12-07-wellstrap-design.md` (stage row 14, open items: compressors, surface pumps, job sheets, run time and pipe tally named as unbuilt), the stage 14 design ("As built"), `docs/mockups/stage-14/README.md` ("What was built differently")

- [ ] **Step 1: Write** step 24: upgrade commands, what the upgrade adds, numbered checks a person does in a browser, and what to know.
- [ ] **Step 2: Check** `dotnet ef migrations has-pending-model-changes` is clean, and that no file or commit on the branch names the research database or a real maker.
- [ ] **Step 3: Run everything, alone:** `dotnet test` (background, nothing else running, no file edited meanwhile), then `npm test`, `npx tsc -b`, `npm run build`.
- [ ] **Step 4: Commit** "Stage 14 guide and notes".
