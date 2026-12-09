# Stage 3B: Well Tests and Injection Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Well tests and injection readings per completion, entered on sheets under Gauging and on well tabs, with stored daily injection volumes.

**Architecture:** Two aggregates beside stage 3A's in `Gauging/` (`WellTest`, `InjectionReading`) with a manager each for rules, a stored `InjectionDailyVolume` owned by `InjectionCalculator` using the meter-day rule 3A already has, and two application services. React gains two well tabs, two sheets and a switch between the Gauging views.

**Tech Stack:** ABP 11 / .NET 11, EF Core, React 19, TypeScript, TanStack Router and Query, Vitest.

**Spec:** `docs/superpowers/specs/2026-12-08-wellstrap-stage-3b-well-tests-design.md`

## Global Constraints

- The old system is "research data" everywhere; nothing of it (rows, names, identifiers) enters the repository.
- Error codes `WellStrap:WellTests:<Rule>` and `WellStrap:Injection:<Rule>` with sentences in `en.json`.
- Permissions are 3A's: `WellStrap.Gauging`, `.Enter`, `.Close`. Well tabs also need `WellStrap.Wells`.
- Every entity is `IMultiTenant`; every service test file has an isolation test on both tiers.
- Money-like figures rounded to the hundredth on the way in (`GaugingMath.Round`); pressures are whole numbers.
- Every route the React app calls is pinned in `ApiRoutesTests`.
- Tests are written with the code of each task, and watched failing first.

## Review Focus

1. A test edited from rates to volumes (or back) must not keep the other mode's figures.
2. A completion that changed battery: closing follows the battery in force on the entry's date, not today's.
3. Deleting the first injection reading of a meter makes the next the first (adjustment only).
4. A completion whose class changed from injection to producing still shows the readings it has.
5. Two products on one completion are independent meters: a gap in one does not estimate the other.

---

### Task 1: Rules as arithmetic

**Files:** `Domain.Shared/Gauging/GaugingEnums.cs` (add `InjectionProduct {Water=1, Gas=2, CarbonDioxide=3, Other=4}`), `Domain/Gauging/WellTestMath.cs`, tests `Domain.Tests/Gauging/WellTestMathTests.cs`.

**Produces:** `record TestRates(decimal Oil, decimal Water, decimal Gas)`; `WellTestMath.Rates(decimal hours, decimal? oil, decimal? water, decimal? gas, decimal? gasInjected) -> TestRates`; `WellTestMath.MaxHours = 744`.

- [ ] Tests: `A_24_hour_test_gives_its_volumes_as_rates`; `A_6_hour_test_is_scaled_to_a_day` (4.5/1.6/40 with 25 injected over 6 h → 18.00/6.40/60.00); `Gas_injected_is_taken_off_and_never_goes_below_zero`; `A_product_with_no_volume_has_a_zero_rate`; `Rates_round_to_the_hundredth` (1 bbl over 7 h → 3.43).
- [ ] Implement, run, commit.

### Task 2: Well tests

**Files:** `Domain/Gauging/WellTest.cs`, `WellTestManager.cs`, `EntryDay.cs` (shared closed-day and future-date check for a completion and date), EF mapping, error codes, tests `Tenancy.Tests/Gauging/WellTestManagerTests.cs`.

**Produces:** `record WellTestValues(decimal? TestHours, decimal? Oil, decimal? Water, decimal? Gas, decimal? GasInjected, bool UseForAllocation = true, int? TubingPressure, int? CasingPressure, int? LinePressure, string? Choke, decimal? StrokesPerMinute, decimal? StrokeLength, string? Comments)` (Oil/Water/Gas are volumes with hours, rates without); `WellTestManager.SetAsync(Completion, DateOnly, WellTestValues, bool mayChangeClosed, bool autoSave = true) -> WellTest`, `RemoveAsync(Completion, DateOnly, bool mayChangeClosed, bool autoSave = true) -> bool`; `EntryDay.CheckAsync(Completion, DateOnly, bool mayChangeClosed)`.

- [ ] Tests: `A_test_typed_as_rates_stores_them_and_no_volumes`; `A_test_with_hours_stores_volumes_and_works_out_rates`; `Setting_a_test_twice_for_a_day_keeps_one_row`; `Changing_a_test_from_volumes_to_rates_clears_the_volumes_and_hours`; refusals `FutureDate`, `NothingEntered`, `InvalidHours` (0, 745), `NegativeValue`, `GasInjectedNeedsHours`, `OutOfRange`; `A_closed_day_follows_the_battery_the_completion_flowed_to_on_that_date`; `A_completion_with_no_battery_is_never_closed`; `Use_for_allocation_is_on_unless_turned_off`.
- [ ] Implement, run, commit.

### Task 3: Injection readings and stored volumes

**Files:** `Domain/Gauging/InjectionReading.cs`, `InjectionDailyVolume.cs`, `InjectionManager.cs`, `InjectionCalculator.cs`; `GaugingRules.MeterDays` generalised to take dated readings; EF mapping; tests `Tenancy.Tests/Gauging/InjectionTests.cs`.

**Produces:** `record InjectionValues(decimal Reading, decimal Adjustment = 0, int? TubingPressure, int? CasingPressure, string? Comments)`; `InjectionManager.SetAsync(Completion, InjectionProduct, DateOnly, InjectionValues, bool mayChangeClosed, bool autoSave = true)`, `RemoveAsync(...) -> bool`; `InjectionCalculator.ChangedAsync(Guid completionId, InjectionProduct, DateOnly)`, `RebuildAsync(Guid completionId) -> int`, `MatchesRebuildAsync(Guid completionId) -> bool`.

- [ ] Tests: `Two_days_running_give_the_difference`; `A_first_reading_gives_only_its_adjustment`; `A_gap_is_shared_and_marked_estimated`; `Reading_a_missed_day_splits_the_gap`; `Removing_the_first_reading_makes_the_next_the_first`; `A_replaced_meter_with_its_adjustment_is_an_ordinary_day`; `A_replaced_meter_without_one_is_negative_and_stored_as_it_is`; `Two_products_on_a_completion_are_separate_meters`; refusals; closed day; `A_rebuild_after_mixed_saves_changes_nothing`; isolation.
- [ ] Implement, run, commit.

### Task 4: Application services and migration

**Files:** `Application.Contracts/Gauging/WellTestDtos.cs`, `IWellTestsAppService.cs`, `InjectionDtos.cs`, `IInjectionAppService.cs`; `Application/Gauging/WellTestsAppService.cs`, `InjectionAppService.cs`; migration `AddWellTestsAndInjection`; `ApiRoutesTests`; tests `Tenancy.Tests/Gauging/WellTestsAppServiceTests.cs`, `InjectionAppServiceTests.cs`.

**Produces:**
- `IWellTestsAppService`: `GetForWellAsync(Guid wellId) -> ListResultDto<WellTestDto>`; `SaveAsync(Guid completionId, SaveWellTestDto) -> WellTestDto`; `DeleteAsync(Guid completionId, DeleteEntryInput{Date})`; `GetBatteriesAsync() -> ListResultDto<TestBatteryDto>` (battery, route, producing wells, latest test date); `GetSheetAsync(Guid batteryId, GetSheetInput) -> TestSheetDto`; `SaveSheetAsync(Guid batteryId, SaveTestSheetDto) -> TestSheetDto`.
- `IInjectionAppService`: `GetForWellAsync(Guid wellId) -> WellInjectionDto` (completions offered, days newest first incl. estimated days); `SaveAsync(Guid completionId, SaveInjectionReadingDto)`; `DeleteAsync(Guid completionId, DeleteInjectionInput{Product, Date})`; `GetSheetAsync(GetInjectionSheetInput{Date}) -> InjectionSheetDto`; `SaveSheetAsync(SaveInjectionSheetDto) -> InjectionSheetDto`.
- Sheets carry a `Version` and refuse a stale save (`SheetChanged`), save all rows or none, and tell the calculator what changed.

- [ ] Tests (each file): sheet lists the right completions on a date (class in force; existing entries always shown; last test / last reading before the day); save stores and answers with the sheet; only changed rows sent; removal; stale save refused; one bad row saves nothing; closed day with and without Close; view / Enter permissions; well list newest first with "worked out from volumes" visible; injection well view shows estimated days; isolation on both tiers.
- [ ] Implement, add migration, pin routes, run, commit.

### Task 5: Demo data

**Files:** `Domain/DemoData/DemoTestPlan.cs`, `DemoTestPlanBuilder.cs`, `DemoTestLoader.cs`; `DemoDataAppService` (`AddTestsAsync`, status `CanAddTests`, `LoadAsync` calls it); tests in `Domain.Tests/DemoData` and `Tenancy.Tests/DemoData`.

- [ ] Tests: two builds identical; a completion's plan does not depend on the others; every named case present for several load dates; no date in the future; rates never negative; injection readings never decrease except at the two replacements; load through the services' rules, stored volumes match a rebuild; add to a tenant loaded before this stage; refused twice.
- [ ] Implement, run, commit.

### Task 6: React, the well's Tests tab

**Files:** `features/gauging/testsApi.ts`, `testRates.ts` (+ test), `features/wells/detail/TestsTab.tsx`, `TestDialog.tsx`, router, `WellLayout`.

- [ ] Tests: lists tests newest first with where the rates came from; adds a test by rates; adds one by volumes and shows the rates as typed; edits and deletes; refusal beside its field; hidden changes without Enter; tab hidden without Gauging.
- [ ] Implement, run, commit.

### Task 7: React, the well's Injection tab

**Files:** `features/gauging/injectionApi.ts`, `features/wells/detail/InjectionTab.tsx`, `InjectionDialog.tsx`.

- [ ] Tests: shows days newest first with estimates marked and negatives red; adds a reading choosing completion and product, showing the volume since the last reading; edits and deletes; tab shown only for a well with an injection completion or readings.
- [ ] Implement, run, commit.

### Task 8: React, Gauging views and the test sheet

**Files:** `features/gauging/GaugingViews.tsx` (Batteries · Well tests · Injection), `TestBatteriesPage.tsx`, `TestSheetPage.tsx`, `testSheetState.ts` (+ test), router; link from the entry sheet.

- [ ] Tests: view switch; battery list with well counts and latest test; sheet rows with last test; rates mode and volumes mode with live rates; allocation tick; refusals beside cells; saves only changed rows; read-only when closed; asks before leaving; stale save offers reload.
- [ ] Implement, run, commit.

### Task 9: React, the injection sheet

**Files:** `features/gauging/InjectionSheetPage.tsx`, `injectionSheetState.ts` (+ test), router.

- [ ] Tests: groups by route; filter by route and text; live volume, estimate over a gap, negative with the hint about a new meter; saves only changed rows; removal by emptying; date in the address, never past today; read-only rows on closed days; asks before leaving.
- [ ] Implement, run, commit.

### Task 10: Demo button, guide, docs

- [ ] "Add demo tests and injection" on the demo page with tests; first-run guide step 13; mockups README lists what was built differently; parent design open items updated.
- [ ] Full `dotnet test`, `npm test`, typecheck, build; self-review; commit.
