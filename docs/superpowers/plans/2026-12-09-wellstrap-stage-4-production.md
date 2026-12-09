# Stage 4: Production Views and Allocation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each battery's daily production shared among its wells by their latest tests, stored per completion and day, kept current in the save that changes an input, and shown on three screens.

**Architecture:** A pure rule (`AllocationRules`) in `Domain/Production/`, two stored aggregates (`WellDailyAllocation`, `BatteryAllocationDay`) owned by an `AllocationCalculator` that the existing gauging, well test, completion and list code calls after its own save, and one application service. React gains a Production section (two pages) and a Production tab on a well.

**Tech Stack:** ABP 11 / .NET 11, EF Core, React 19, TypeScript, TanStack Router and Query, Vitest.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-4-production-design.md`

## Global Constraints

- The old system is "research data" everywhere; nothing of it (rows, names, identifiers) enters the repository.
- The rule is section 6 of the spec, case by case; nothing allocates by a rule not written there.
- Volumes are rounded to the hundredth (`GaugingMath.Round`); on an allocated day the wells sum exactly to the battery figure.
- A day on or before the battery's `ClosedThrough` is never recalculated except by the explicit action with Close periods.
- New permission `WellStrap.Production`; recalculating also needs `WellStrap.Gauging.Close`; the well tab also needs `WellStrap.Wells`.
- Error codes `WellStrap:Production:<Rule>` with sentences in `en.json`.
- Every entity is `IMultiTenant`; the service test file has an isolation test on both tiers.
- Every route the React app calls is pinned in `ApiRoutesTests`.
- Tests are written with the code of each task, and watched failing first.

## Review Focus

1. A well that changed battery mid-month: each day goes to the battery in force that day, and both batteries' days are recalculated when the change is entered, corrected or deleted.
2. A backdated test recalculates only up to the completion's next usable test, and never a closed day.
3. A battery day whose production row disappears (its last gauge deleted) loses its allocation rows too.
4. A month containing unallocated days never shows a total as complete, on any of the three screens.
5. A negative battery day, and a battery figure of 0.01 among many wells, still sum exactly and give no well a sign opposite to the battery's unless it holds the remainder.

---

### Task 1: The rule as arithmetic

**Files:** `Domain.Shared/Production/ProductionEnums.cs`, `Domain/Production/AllocationRules.cs`, tests `Domain.Tests/Production/AllocationRulesTests.cs`.

**Produces:**
- `enum AllocationStatus { Allocated = 1, NotGauged = 2, NoTest = 3, NoProducingWell = 4 }`
- `record Participant(Guid CompletionId, string Name, bool IsProducing, bool WasJustShutIn, decimal? BasisRate, bool BasisIsFullDayTestToday)`
- `record ProductResult(AllocationStatus Status, IReadOnlyDictionary<Guid, (decimal Volume, decimal Share)> Wells, decimal EffectiveTotal, int LackingTest)`
- `AllocationRules.Share(decimal? batteryFigure, IReadOnlyList<Participant> participants) -> ProductResult`

- [ ] Tests, one per case of spec section 6 with hand-worked numbers: `No_battery_figure_is_not_gauged`; `One_producing_well_takes_everything` (even with no test); `Wells_share_by_their_tests` (4.20 / 3.10 / 18.40 of 25.00 → 4.09 / 3.02 / 17.89); `A_well_that_is_not_producing_gets_nothing`; `A_full_day_test_today_counts_even_when_not_producing`; `A_producing_well_without_a_test_stops_the_day` (NoTest, LackingTest = 1); `A_zero_day_gives_every_well_zero_even_without_tests`; `Tests_that_are_all_zero_share_evenly`; `Nobody_producing_and_nothing_made_is_zero`; `Wells_just_shut_in_share_what_was_made` (by basis, and evenly when all zero); `Just_shut_in_without_a_test_is_no_test`; `Nobody_producing_and_something_made_is_no_producing_well`; `The_remainder_goes_to_the_largest_share_first_by_name_on_a_tie` (10.00 among three equal → 3.34 / 3.33 / 3.33); `Wells_always_sum_to_the_battery` (a table of awkward figures including 0.01 among seven and -12.37); `No_participants_and_something_made_is_no_producing_well`.
- [ ] Implement, run, commit.

### Task 2: Stored allocations and the calculator

**Files:** `Domain/Production/WellDailyAllocation.cs`, `BatteryAllocationDay.cs`, `AllocationCalculator.cs`; EF mapping in `WellStrapDbContext.cs` (`WsWellDailyAllocations` unique CompletionId+Date, index BatteryId+Date; `WsBatteryAllocationDays` unique BatteryId+Date); tests `Tenancy.Tests/Production/AllocationCalculatorTests.cs` with a `ProductionTestBase : GaugingTestBase`.

**Consumes:** `BatteryDailyProduction` (Oil, Water, Gas per battery and date), `WellTest` (rates, `UseForAllocation`, `TestHours`), `Completion.Assignments`, `EntryDay.AssignmentOn`, `CompletionStatus.IsProducing/IncludeInAllocation`, `CompletionClass.IsProducing`, `Battery.ClosedThrough`.

**Produces:**
- `WellDailyAllocation`: CompletionId, BatteryId, Date, Oil?, Water?, Gas?, OilShare?, WaterShare?, GasShare?, TestDate?, TestOilRate?, TestWaterRate?, TestGasRate?, IsProducing.
- `BatteryAllocationDay`: BatteryId, Date, OilStatus, WaterStatus, GasStatus, Participants, Producing, LackingTest, OilTestTotal, WaterTestTotal, GasTestTotal.
- `AllocationCalculator.DaysChangedAsync(Guid batteryId, DateOnly from, DateOnly to, bool includeClosed = false) -> int` (rows that differed); `BatteryChangedAsync(Guid batteryId, DateOnly from)` (through the battery's last production day); `AllChangedAsync()`; `RebuildAsync(Guid batteryId) -> int`; `MatchesRebuildAsync(Guid batteryId) -> bool`.

- [ ] Tests: `Three_wells_share_a_gauged_day_by_their_tests`; `The_latest_usable_test_on_or_before_the_day_is_used` (a later test, an unmarked test, and an unmarked 24-hour test on the day); `A_well_is_allocated_on_the_battery_it_flowed_to_that_day` (moved mid-window; Review Focus 1); `A_shut_in_well_gets_nothing_and_a_status_left_out_of_allocation_is_not_listed`; `An_injection_well_on_the_battery_takes_no_part`; `A_day_with_no_production_row_has_no_allocation_rows` (Review Focus 3); `An_untested_well_leaves_the_day_unallocated_with_the_count`; `Closed_days_are_skipped_unless_asked`; `Products_are_allocated_independently`; `A_rebuild_matches_what_is_stored_and_a_dry_run_changes_nothing`; isolation on both tiers.
- [ ] Implement (a dry-run comparison must not change tracked rows), run, commit.

### Task 3: Keeping allocations current

**Files:** modify `Domain/Gauging/GaugingCalculator.cs` (after battery production rows are synced, call the allocation calculator for the dates touched), `Application/Gauging/WellTestsAppService.cs` and `DemoData` loaders where tests are written, `Domain/Wells/CompletionManager.cs` callers in `Application/Wells/*AppService.cs` (record change, correct, delete history row, delete completion/wellbore/well), `Application/Lists/ListsAppService.cs` (status and class flag changes); `Domain/Production/AllocationTriggers.cs`; tests `Tenancy.Tests/Production/AllocationTriggerTests.cs`.

**Produces:** `AllocationTriggers.TestChangedAsync(Completion, DateOnly testDate)` (from the test's date through the day before the completion's next usable test, or the last production day, on each battery it flowed to in that span); `AssignmentsChangedAsync(Completion, DateOnly from, IEnumerable<Guid> batteryIdsBefore)`; `FlagsChangedAsync()`.

- [ ] Tests, each through the real application service: `Saving_a_gauge_allocates_the_day`; `Deleting_the_only_gauge_removes_the_allocation`; `A_new_test_changes_shares_from_its_date_up_to_the_next_test` (Review Focus 2); `Removing_a_test_falls_back_to_the_one_before`; `Unmarking_a_test_for_allocation_stops_it_being_used`; `Moving_a_well_recalculates_both_batteries_from_that_date`; `Correcting_and_deleting_a_history_row_recalculate`; `Shutting_a_well_in_recalculates`; `A_late_test_does_not_change_a_closed_day`; `Turning_a_status_out_of_allocation_recalculates_every_battery`; `Deleting_a_well_recalculates_its_battery`; after each, `MatchesRebuildAsync` is true.
- [ ] Implement, run the whole Gauging and Wells tenancy tests as well, commit.

### Task 4: Application service, permission, migration

**Files:** `Application.Contracts/Permissions/*` (add `WellStrapPermissions.Production.Default = "WellStrap.Production"`, definition, `en.json`, admin role grant in the migrator's seeding as for Gauging), `Application.Contracts/Production/ProductionDtos.cs`, `IProductionAppService.cs`, `Application/Production/ProductionAppService.cs`, migration `AddAllocations`, `ApiRoutesTests`, tests `Tenancy.Tests/Production/ProductionAppServiceTests.cs`.

**Produces** (months travel as `"yyyy-MM"` inside input objects):
- `GetMonthAsync(GetMonthInput { Month }) -> ProductionMonthDto { Month, DaysInMonthSoFar, Batteries[] { Id, Name, RouteId, RouteName, Wells, Oil, Water, Gas, DaysGauged, DaysNotAllocated } }`
- `GetBatteryMonthAsync(Guid id, GetMonthInput) -> BatteryMonthDto { BatteryId, BatteryName, RouteName, Month, ClosedThrough, CanRecalculate, Days[] { Date, Oil, Water, Gas, OilStatus, WaterStatus, GasStatus, LackingTest, OilTestTotal, WaterTestTotal, GasTestTotal }, Wells[] { CompletionId, WellId, Name, StatusName, IsProducing, TestDate, TestOilRate, TestWaterRate, TestGasRate, Days[] { Date, Oil, Water, Gas } } }`
- `GetForWellAsync(Guid id) -> WellProductionDto { Completions[] { CompletionId, Name }, Months[] { Month, CompletionId, BatteryNames, Oil, Water, Gas, DaysAllocated, Days, DaysProducing }, Recent[] (last 90 days) { Date, CompletionId, Oil, Water, Gas } }`
- `GetWellMonthAsync(Guid id, GetMonthInput) -> ListResultDto<WellDayDto { Date, CompletionId, BatteryId, BatteryName, Oil, Water, Gas, OilShare, OilStatus, WaterStatus, GasStatus, TestDate, TestOilRate, TestWaterRate, TestGasRate, IsProducing }>`
- `RecalculateAsync(Guid id, RecalculateInput { Month, IncludeClosed }) -> BatteryMonthDto` (`WellStrap:Production:ClosedDaysNeedClose` when closed days are asked for without Close periods)

- [ ] Tests: month list totals, days gauged and not allocated, a battery with nothing; battery month days, statuses, test totals, wells with their test and its date, a well present for part of the month; well months and days across a battery change, a month with unallocated days counted as partial (Review Focus 4); recalculate with and without closed days and the permission; permissions for each method; isolation on both tiers.
- [ ] Implement, add the migration, pin routes and query names, run, commit.

### Task 5: Demo data

**Files:** modify `Domain/DemoData/DemoDataPlanBuilder.cs` (named cases dated relative to the load day: a Mesa Verde Unit well moved to another battery about 40 days before; one shut in for seven days about 30 days before; one newly completed about 25 days before), `DemoTestPlanBuilder.cs` (the new well's first test about 15 days before, so ten days lack a test), `Application/DemoData/DemoDataAppService.cs` (`AddAllocationsAsync`, status `CanAddAllocations`, full load ends by rebuilding every demo battery), contracts, error code `AllocationsAlreadyLoaded`, tests in `Domain.Tests/DemoData/*` and `Tenancy.Tests/DemoData/DemoAllocationTests.cs`.

- [ ] Tests: the plan builders carry each named case for several load dates; after a load every allocated battery day's wells sum to the battery for each product; each named case reads back through `ProductionAppService` (two batteries in one month for the moved well, zero days for the shut-in one, NoTest days then allocated days for the new one); `MatchesRebuildAsync` for every demo battery; `AddAllocationsAsync` on a tenant with gauging and tests but no allocations, and its refusals; existing demo tests still pass (wells count, gauging and tests figures).
- [ ] Implement, run all DemoData tests, commit.

### Task 6: React API, formatting and the Production page

**Files:** `react/src/features/production/api.ts`, `month.ts` (parse, previous/next, label, never past this month), `status.tsx` (badges and reason wording), `ProductionPage.tsx`, routes `/production` (search `month`, `route`) in `router.tsx` and `test/render.tsx`, menu item in the layout for `WellStrap.Production`, tests `month.test.ts`, `ProductionPage.test.tsx`.

- [ ] Tests: `month.ts` arithmetic across a year end and the "no later than this month" rule; the page lists batteries by route with totals, days gauged and the three badges (all allocated, N days not allocated, not gauged); month buttons and the address; route filter; a battery links to its month; empty and error states; the menu item appears only with the permission.
- [ ] Implement, run, commit.

### Task 7: A battery's month

**Files:** `react/src/features/production/BatteryMonthPage.tsx`, `RecalculateDialog.tsx`, route `/production/$batteryId/$month`, tests `BatteryMonthPage.test.tsx`.

- [ ] Tests: the days table with battery figures, sum of tests and difference for oil, and each status with its reason; a `NoTest` reason links to `/gauging/tests/$batteryId/$date` and `NotGauged` to `/gauging/$batteryId/$date` (only for those with Gauging); the alert counting unallocated days; the by-well grid for oil, switching to water and gas, amber dashes on unallocated days, "not on battery" for days a well was elsewhere, totals over allocated days only (Review Focus 4); the wells' tests with age and an old test (over 60 days) pointed out; month navigation; Recalculate shown only when allowed, asking before closed days, and showing the refreshed month; a bad month in the address.
- [ ] Implement, run, commit.

### Task 8: The well's Production tab

**Files:** `react/src/features/wells/detail/ProductionTab.tsx`, `ProductionChart.tsx` (inline SVG, no chart library), `WellLayout.tsx` (tab for `WellStrap.Production`), route `/wells/$wellId/production`, tests `ProductionTab.test.tsx`, `WellLayout.test.tsx`.

- [ ] Tests: months newest first with totals and "N of M" days, partial months marked; opening a month loads and shows its days with the test used, share and reasons; a well with two completions shows a Completion column and sums; the chart draws one point per recent day, a gap for unallocated days, switches product, and has a text alternative; nothing recorded yet; the tab appears only with the permission.
- [ ] Implement, run, commit.

### Task 9: Demo button, guide, wrap-up

**Files:** `react/src/features/demo-data/*` (button "Add demo allocations", wording), `docs/operations/first-run.md` (step 14), `docs/mockups/stage-4/README.md` (what was built differently), parent design open items, spec "As built" section.

- [ ] Tests for the button and its refusal.
- [ ] Full `dotnet test`, `npm test`, typecheck, build. Look at the three screens rendered with sample data.
- [ ] Final review against the Review Focus list; fix Critical and Important findings test-first; ledger the rest.
