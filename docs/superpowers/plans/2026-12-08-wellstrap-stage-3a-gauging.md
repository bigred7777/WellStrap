# WellStrap Stage 3A: Battery Gauging Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Tanks and meters on each battery, a one-screen daily entry sheet, and stored daily tank, meter and battery volumes that are always what the entries give.

**Architecture:** The arithmetic is pure functions (`TankTable`, `GaugingMath`). A domain service, `GaugingCalculator`, owns the stored results: every save tells it which tank, meter or battery days changed and it recalculates them in the same transaction; a rebuild from entries must give the same rows. One app service call saves a whole sheet. The React sheet mirrors the arithmetic for live totals and takes the server's answer as final.

**Tech Stack:** ABP 11 / .NET 11 / EF Core; React 19, TypeScript, TanStack Router and Query, Tailwind v4, Vitest, Testing Library, msw. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-08-wellstrap-stage-3a-gauging-design.md`

## Global Constraints

- Nothing from the research data enters the repository; refer to it only as "research data".
- Commits as Jeffrey Grizzle with the session trailers. No push or pull request without the owner's say-so.
- Volumes: barrels (liquids) and MCF (gas), `decimal(12,2)`, rounded half away from zero at the point of storing. Heights: inches, `decimal(7,2)`, multiples of 0.25, 0 to 600.
- Dates are `DateOnly`; no entry after today (`Clock.Now` date).
- No database triggers. Stored results change only through `GaugingCalculator`.
- Entries on or before `Battery.ClosedThrough` need `WellStrap.Gauging.Close`.
- Business refusals use `WellStrap:Gauging:<Rule>` codes with an `en.json` sentence.
- Every route the React app calls is pinned in `ApiRoutesTests`.
- Existing demo wells and their detail are not changed by anything here.
- User-facing text: plain words; "est." marks an estimate; heights shown as `12' 6 1/4"`.

## Review Focus

- A gauge entered into the middle of an estimated gap must un-estimate exactly that gap and leave days outside it alone. Test: Task 4 `Entering_a_missing_gauge_replaces_the_estimates_on_both_sides_of_it`.
- Deleting the only gauge of a tank must remove its volume rows and the battery rows that existed only because of it. Test: Task 4 `Deleting_the_last_entry_of_a_day_removes_the_battery_row`.
- Two people saving the same sheet: the second save must not silently overwrite the first. Test: Task 5 `Saving_a_sheet_that_changed_underneath_is_refused`.
- A strap table whose first row is above the gauge height, and one with a single row, must give a finite, sensible volume. Test: Task 1 `A_gauge_below_the_first_row_backs_off_from_that_row`.
- Typing a height like `12 6.5` or `150` (inches only) on the sheet must mean one thing, shown back before saving. Test: Task 9 `reads heights typed as feet and inches or as inches and shows them back`.

---

### Task 1: Pure calculations

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Gauging/GaugingEnums.cs`, `src/WellheadDynamics.WellStrap.Domain/Gauging/{TankTable.cs,GaugingMath.cs}`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Gauging/{TankTableTests.cs,GaugingMathTests.cs}`

**Interfaces:**
- Produces:
  - `enum TankProduct { Oil = 1, Water = 2, Other = 3 }`, `enum MeterProduct { Oil = 1, Water = 2, Gas = 3, Other = 4 }`, `enum MeterCounts { Counted = 1, Deducted = 2, NotCounted = 3 }`, `enum DayState { NotStarted = 0, Partial = 1, Done = 2 }`.
  - `record StrapRow(decimal Height, decimal Barrels, decimal BarrelsPerInch)`.
  - `static class TankTable`: `decimal Barrels(decimal height, decimal barrelsPerInch, IReadOnlyList<StrapRow>? rowsInForce)` (unrounded); `bool IsValidHeight(decimal height)` (0..600, multiple of 0.25).
  - `record DatedValue(DateOnly Date, decimal Value)`; `record DailyValue(DateOnly Date, decimal Value, bool IsEstimated, int DaysCovered)`.
  - `static class GaugingMath`:
    - `IEnumerable<DailyValue> Interpolate(DatedValue earlier, DatedValue later)`: the days after `earlier` up to and including `later`; missed days straight-line and estimated; `later` not estimated, `DaysCovered` = gap.
    - `IEnumerable<DailyValue> Spread(DateOnly previous, DateOnly current, decimal volume)`: one value per day after `previous` through `current`, equal shares, estimated when the gap is over one day; shares rounded to 2 decimals with the remainder on `current`.
    - `decimal Round(decimal value)` (2 decimals, away from zero).
    - `record ProductParts(decimal Stock, decimal PreviousStock, decimal Meters, decimal Tickets, decimal Direct)` with `decimal Total => Meters + Stock - PreviousStock + Tickets + Direct`.

- [ ] **Step 1: Write the failing tests**

```csharp
// TankTableTests
Without_a_table_barrels_are_height_times_the_factor()            // 150.25 in x 1.67 = 250.9175
At_a_row_the_rows_barrels_are_used()
Between_rows_it_backs_off_from_the_row_above()                   // rows (60, 100, 1.6), (120, 200, 1.7); 90 in -> 200 - 30*1.7 = 149
A_gauge_below_the_first_row_backs_off_from_that_row()            // 30 in -> 100 - 30*1.6 = 52
Above_the_top_row_it_adds_from_the_top_row()                     // 130 in -> 200 + 10*1.7 = 217
A_single_row_table_works_above_and_below()
An_empty_table_falls_back_to_the_factor()
Heights_are_valid_from_0_to_600_in_quarter_inches()              // 0, 0.25, 600 ok; -0.25, 600.25, 12.1 not
// GaugingMathTests
Consecutive_days_give_one_measured_value()
A_three_day_gap_gives_two_estimates_and_a_measured_day()         // 100 on the 1st, 160 on the 4th -> 120 est, 140 est, 160 (DaysCovered 3)
Spreading_a_volume_over_three_days_keeps_the_total()             // 100 over 3 -> 33.33, 33.33, 33.34; all estimated
Spreading_over_one_day_is_not_an_estimate()
Rounding_is_to_cents_away_from_zero()                            // 1.005 -> 1.01, -1.005 -> -1.01
A_products_total_is_meters_plus_stock_change_plus_tickets_plus_direct()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter Gauging`. Expected: FAIL (types missing).
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the gauging calculations`.

### Task 2: Equipment

**Files:**
- Create: `Domain/Gauging/{Tank.cs,StrapTable.cs,Meter.cs,EquipmentManager.cs}`, `Application.Contracts/Gauging/{EquipmentDtos.cs,IBatteryEquipmentAppService.cs}`, `Application/Gauging/BatteryEquipmentAppService.cs`
- Modify: `Domain/Operators/Battery.cs`, `Domain.Shared/Lists/ListKind.cs`, `Domain/Lists/DefaultListsDataSeedContributor.cs`, `Domain.Shared/WellStrapDomainErrorCodes.cs`, `en.json`, `Application.Contracts/Operators/*` (battery DTOs), `Application/Operators/BatteriesAppService.cs`, `Application.Contracts/Permissions/*`, `EntityFrameworkCore/WellStrapDbContext.cs`
- Test: `test/...Domain.Tests/Gauging/EquipmentTests.cs`, `test/...Tenancy.Tests/Gauging/{GaugingTestBase.cs,BatteryEquipmentAppServiceTests.cs}`

**Interfaces:**
- Produces:
  - `Battery.ClosedThrough : DateOnly?`, `Latitude`, `Longitude`, `Comments`; `bool Battery.IsClosedOn(DateOnly)`.
  - `Tank` (aggregate): `BatteryId, Name, Product, NominalCapacity, BarrelsPerInch, UsesStrapTable, IsActive, SortOrder, Comments`.
  - `StrapTable` (aggregate): `TankId, EffectiveDate, Rows` (`StrapTableRow { Height, Barrels, BarrelsPerInch }`); `SetRows(IEnumerable<StrapRow>)` validates ascending unique heights, at least one row, positive barrels per inch.
  - `Meter` (aggregate): `BatteryId, Name, Product, Counts, MeterTypeId, IsActive, SortOrder, Comments`.
  - `ListKind.MeterType = 9, PurchaserTransporter = 10, RunTicketDisposition = 11`; dispositions seeded: Sale, Transfer, Skim, Disposal, Other.
  - Permissions `WellStrap.Gauging`, `.Gauging.Enter`, `.Gauging.Close`.
  - `IBatteryEquipmentAppService` (all `[Authorize(Setup)]` except the read, which needs `Gauging` or `Setup`):
    - `Task<BatteryEquipmentDto> GetAsync(Guid id)` (battery fields, tanks with their strap tables, meters)
    - `CreateTankAsync(Guid id, SaveTankDto)`, `UpdateTankAsync(Guid id, Guid tankId, SaveTankDto)`, `DeleteTankAsync(Guid id, Guid tankId)`
    - `SaveStrapTableAsync(Guid id, Guid tankId, SaveStrapTableDto)` (upsert by effective date), `DeleteStrapTableAsync(Guid id, Guid strapTableId)`
    - `CreateMeterAsync`, `UpdateMeterAsync`, `DeleteMeterAsync` (same shape)
    - each returns the `BatteryEquipmentDto`.
  - Codes: `WellStrap:Gauging:TankNameInUse`, `MeterNameInUse`, `InvalidFactor`, `StrapRowsOutOfOrder`, `StrapTableEmpty`, `TankHasEntries`, `MeterHasEntries`, `NotInThisBattery`.

- [ ] **Step 1: Write the failing tests**

```csharp
// EquipmentTests
A_strap_table_needs_at_least_one_row()
Strap_rows_must_ascend_without_repeats()
A_tank_factor_must_be_above_zero()
A_battery_is_closed_on_and_before_its_closed_through_date()
// BatteryEquipmentAppServiceTests
A_tank_is_created_read_changed_and_deleted()
Two_tanks_of_a_battery_cannot_share_a_name_but_two_batteries_can()
A_strap_table_is_saved_replaced_by_date_and_deleted()
A_meter_is_created_read_changed_and_deleted()
A_tank_of_another_battery_is_refused()                           // NotInThisBattery
A_new_tenant_gets_the_run_ticket_dispositions()
Equipment_changes_need_the_setup_permission()
Equipment_is_not_visible_from_another_tenant()
```

- [ ] **Step 2: Run** `dotnet test --filter "Equipment"`. Expected: FAIL.
- [ ] **Step 3: Implement.** No migration yet (Task 5 adds one for the stage). `TankHasEntries` and `MeterHasEntries` are wired in Task 3.
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: add tanks, strap tables and meters`.

### Task 3: Entries and their rules

**Files:**
- Create: `Domain/Gauging/{TankGauge.cs,MeterReading.cs,RunTicket.cs,DirectEntry.cs,EntryManager.cs}`
- Modify: `Domain/Gauging/EquipmentManager.cs` (delete refusals), `WellStrapDomainErrorCodes.cs`, `en.json`, `WellStrapDbContext.cs`
- Test: `test/...Tenancy.Tests/Gauging/EntryManagerTests.cs`

**Interfaces:**
- Produces:
  - `TankGauge { TankId, BatteryId, Date, Height, WaterInOil, SealOff, SealOn, Comments }` unique (TankId, Date).
  - `MeterReading { MeterId, BatteryId, Date, Reading, Adjustment, Comments }` unique (MeterId, Date).
  - `RunTicket { TankId, BatteryId, Date, TicketNumber, OpeningHeight?, ClosingHeight?, Barrels?, DispositionId?, PurchaserTransporterId?, BsAndW?, Gravity?, Temperature?, SealOff, SealOn, Time?, Comments }` unique (TankId, Date, TicketNumber).
  - `DirectEntry { BatteryId, Date, Oil, Water, Gas, Comments }` unique (BatteryId, Date).
  - `EntryManager` (domain service; `bool mayChangeClosed` passed by the caller):
    - `Task<TankGauge> SetGaugeAsync(Battery, Tank, DateOnly, GaugeValues, bool mayChangeClosed)` (insert or update), `Task RemoveGaugeAsync(...)`
    - the same pair for `MeterReading` (`ReadingValues`), `DirectEntry` (`DirectValues`)
    - `Task<RunTicket> SetTicketAsync(Battery, Tank, DateOnly, Guid? ticketId, TicketValues, bool mayChangeClosed)`, `RemoveTicketAsync`
    - each returns after saving the entity; none touches stored results.
  - Codes: `FutureDate`, `PeriodClosed`, `InvalidHeight`, `NegativeValue`, `WaterInOilNotOilTank`, `WaterInOilAboveVolume`, `TicketNeedsHeightsOrBarrels`, `TicketClosingAboveOpening`, `TicketNumberInUse`, `InactiveEquipment`.

- [ ] **Step 1: Write the failing tests**

```csharp
Setting_a_gauge_twice_for_a_day_keeps_one_row_with_the_later_values()
A_gauge_after_today_is_refused()
A_height_off_the_quarter_inch_or_out_of_range_is_refused()
Water_in_oil_is_refused_on_a_water_tank_and_above_the_tanks_volume()
An_entry_on_a_closed_day_is_refused_unless_the_caller_may_change_closed_days()
A_ticket_needs_heights_or_barrels_and_closing_not_above_opening()
Two_tickets_on_a_tank_and_day_cannot_share_a_number()
A_new_entry_for_inactive_equipment_is_refused_but_an_old_one_can_be_changed()
A_tank_or_meter_with_entries_cannot_be_deleted()
A_direct_entry_may_be_negative()
```

- [ ] **Step 2: Run** `dotnet test --filter EntryManager`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: add gauges, meter readings, run tickets and direct entries`.

### Task 4: Stored results and the calculator

**Files:**
- Create: `Domain/Gauging/{TankDailyVolume.cs,MeterDailyVolume.cs,BatteryDailyProduction.cs,GaugingCalculator.cs}`
- Modify: `WellStrapDbContext.cs`
- Test: `test/...Tenancy.Tests/Gauging/GaugingCalculatorTests.cs`

**Interfaces:**
- Consumes: Task 1 math, Task 3 entries.
- Produces:
  - `TankDailyVolume { TankId, BatteryId, Date, Volume, WaterInOil, IsEstimated, DaysCovered }` unique (TankId, Date).
  - `MeterDailyVolume { MeterId, BatteryId, Date, Volume, IsEstimated, DaysCovered }` unique (MeterId, Date).
  - `BatteryDailyProduction { BatteryId, Date, Oil, Water, Gas, OilStock, OilPreviousStock, OilMeters, OilTickets, OilDirect, (same five for Water), GasMeters, GasDirect, IsOilEstimated, IsWaterEstimated, IsGasEstimated }` unique (BatteryId, Date).
  - `GaugingCalculator`:
    - `Task TankChangedAsync(Guid tankId, DateOnly date)`: rebuilds that tank's volume rows from the entered day before `date` (or `date`) through the next entered day after it, then the battery days touched plus one.
    - `Task MeterChangedAsync(Guid meterId, DateOnly date)`: same for a meter.
    - `Task BatteryDayChangedAsync(Guid batteryId, DateOnly date)`: tickets and direct entries; recalculates that battery day only.
    - `Task TankTableChangedAsync(Guid tankId, DateOnly from)`: recalculates the tank from `from`, and ticket-derived battery days; skips days closed for the battery.
    - `Task RebuildBatteryAsync(Guid batteryId)`: deletes and recreates all three kinds of rows for the battery.
    - `Task<bool> MatchesRebuildAsync(Guid batteryId)` (test support, in the Domain project): true when a rebuild would change nothing.
  - Ticket barrels: `Barrels ?? TankTable(opening) - TankTable(closing)` with the table in force on the ticket date.

- [ ] **Step 1: Write the failing tests** (each ends with `MatchesRebuildAsync(...).ShouldBeTrue()`)

```csharp
One_tank_gauged_two_days_running_gives_the_stock_change_as_oil()       // 1.67 bbl/in; 120 in then 132 in -> 20.04
The_first_gauge_of_a_tank_is_opening_stock_not_production()
Water_in_oil_moves_from_oil_to_water()
A_water_tank_counts_toward_water()
A_run_ticket_adds_back_what_was_hauled()                               // stock down 180, ticket 180 -> oil unchanged by the haul
A_ticket_from_heights_uses_the_tank_table_on_its_date()
Counted_meters_add_and_deducted_meters_subtract()
A_meters_first_reading_gives_only_its_adjustment()
A_direct_entry_is_added_to_each_product()
An_other_tank_and_an_other_meter_count_toward_nothing()
A_missed_day_is_estimated_and_the_two_days_share_the_change()          // battery rows on both days, IsOilEstimated on the missed one
Entering_a_missing_gauge_replaces_the_estimates_on_both_sides_of_it()
Changing_a_gauge_changes_its_day_and_the_next_day_only()
Deleting_a_gauge_in_the_middle_re_estimates_across_the_gap()
Deleting_the_last_entry_of_a_day_removes_the_battery_row()
A_meter_gap_spreads_the_volume_and_marks_each_day_estimated()
Changing_a_tank_factor_recalculates_from_its_date_and_skips_closed_days()
A_new_strap_table_applies_from_its_effective_date()
Negative_production_is_stored_as_it_is()
A_rebuild_after_a_run_of_mixed_saves_changes_nothing()                 // 30 scripted saves, deletes and changes on a 3-tank, 2-meter battery
Results_of_one_tenant_are_not_visible_from_another()
```

- [ ] **Step 2: Run** `dotnet test --filter GaugingCalculator`. Expected: FAIL.
- [ ] **Step 3: Implement.** One private method computes a battery day from the rows of that day and the day before; both the incremental paths and the rebuild call it.
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: add stored daily volumes and the gauging calculator`.

### Task 5: Gauging service, permissions, migration

**Files:**
- Create: `Application.Contracts/Gauging/{GaugingDtos.cs,IGaugingAppService.cs}`, `Application/Gauging/GaugingAppService.cs`, migration `AddGauging`
- Modify: `Application/Gauging/BatteryEquipmentAppService.cs` (calls the calculator on factor and strap changes), permission definition provider, `en.json`, `test/...Host.Tests/ApiRoutesTests.cs`
- Test: `test/...Tenancy.Tests/Gauging/{GaugingAppServiceTests.cs,GaugingIsolationTests.cs}`

**Interfaces:**
- Produces `IGaugingAppService`:
  - `Task<ListResultDto<BatteryDayDto>> GetBatteriesAsync(DateOnly date, Guid? routeId = null, string? filter = null)`: active batteries with `State` (`DayState`: Done when every active oil and water tank has a gauge and every active counted or deducted meter a reading, or there is a direct entry and no tanks or meters; Partial when some; else NotStarted), `Oil, Water, Gas` (null when no row), `IsClosed`, `RouteName`.
  - `Task<SheetDto> GetSheetAsync(Guid id, DateOnly date)`: battery, `IsClosed`, `ClosedThrough`, `CanChange`, `Version` (a hash of the day's entries), tank rows (tank, table in force as rows, previous gauge and volume, today's gauge and volume), meter rows (meter, previous reading and date, today's reading and volume), tickets, direct entry, `Production` (the stored row with its parts) and `PreviousProduction`.
  - `Task<SheetDto> SaveSheetAsync(Guid id, DateOnly date, SaveSheetDto input)` `[Authorize(Gauging.Enter)]`: `Version`, `Gauges[]` (`TankId`, values or `Remove`), `Readings[]`, `Tickets[]` (`Id?`, values or `Remove`), `Direct` (values, `Remove`, or absent for no change). Applies through `EntryManager`, then calls the calculator once per changed tank, meter and battery day. Refused with `WellStrap:Gauging:SheetChanged` when `Version` is stale.
  - `Task<BatteryEquipmentDto> CloseAsync(Guid id, CloseDto input)` `[Authorize(Gauging.Close)]`: sets or clears `ClosedThrough` (not after today).
  - `Task RecalculateAsync(Guid id)` `[Authorize(Gauging.Close)]`.
- Routes to pin: `GET /api/app/gauging/batteries`, `GET /api/app/gauging/{id}/sheet`, `POST /api/app/gauging/{id}/save-sheet`, `POST /api/app/gauging/{id}/close`, `POST /api/app/gauging/{id}/recalculate`, and the equipment routes from Task 2 as Swagger lists them.

- [ ] **Step 1: Write the failing tests**

```csharp
A_sheet_lists_active_tanks_and_meters_with_yesterdays_values()
Saving_a_sheet_stores_entries_and_returns_the_days_production_with_its_parts()
Saving_only_sends_what_changed_and_leaves_other_rows_alone()
Removing_a_gauge_through_the_sheet_removes_it()
Saving_a_sheet_that_changed_underneath_is_refused()                  // SheetChanged; nothing saved
One_bad_row_saves_nothing()                                           // second gauge invalid -> first not saved either
A_closed_day_cannot_be_saved_without_the_close_permission_and_can_with_it()
Closing_cannot_be_dated_after_today()
The_battery_list_shows_done_partial_and_not_started()
A_direct_entry_battery_with_no_tanks_is_done_once_entered()
The_battery_list_filters_by_route_and_text()
Viewing_needs_the_gauging_permission_and_saving_needs_enter()
Changing_a_factor_through_setup_recalculates_open_days()
Recalculate_rebuilds_and_changes_nothing_when_all_is_well()
Gauging_of_one_tenant_is_invisible_to_another_on_both_tiers()
The_addresses_the_app_calls_exist()                                   // ApiRoutesTests
```

- [ ] **Step 2: Run** `dotnet test --filter "Gauging"`. Expected: FAIL.
- [ ] **Step 3: Implement.** Add the migration: `dotnet ef migrations add AddGauging`. It must create exactly: tanks, strap tables, strap table rows, meters, tank gauges, meter readings, run tickets, direct entries, the three result tables, and four columns on batteries.
- [ ] **Step 4: Run** `dotnet test`. Expected: all PASS.
- [ ] **Step 5: Commit** `feat: add the gauging service, permissions and migration`.

### Task 6: Demo gauging

**Files:**
- Create: `Domain/DemoData/{DemoGaugingPlan.cs,DemoGaugingPlanBuilder.cs,DemoGaugingLoader.cs}`
- Modify: `Application.Contracts/DemoData/IDemoDataAppService.cs`, `Application/DemoData/DemoDataAppService.cs`, `en.json`, `ApiRoutesTests.cs`
- Test: `test/...Domain.Tests/DemoData/DemoGaugingPlanBuilderTests.cs`, `test/...Tenancy.Tests/DemoData/DemoGaugingTests.cs`

**Interfaces:**
- Produces:
  - `DemoGaugingPlanBuilder.Build(IReadOnlyList<DemoBatteryInfo> batteries, DateOnly today)` where `DemoBatteryInfo(string Name, int ActiveOilWells, int ActiveGasWells)`; per-battery seed from the battery name; 90 days ending yesterday.
  - `DemoGaugingLoader.ReadBatteriesAsync()`, `LoadAsync(DemoGaugingPlan)` (entries through `EntryManager`, then one `RebuildBatteryAsync` per battery), `AnyGaugingAsync()`.
  - `DemoDataStatusDto.CanAddGauging`; `IDemoDataAppService.AddGaugingAsync()` (route as ABP names it; pin it); `LoadAsync` loads wells, detail and gauging. Codes `WellStrap:DemoData:NoDemoBatteries`, `GaugingAlreadyLoaded`.
  - Named cases by battery order: 1 strap table re-strapped on day 45; 2 direct entry, no tanks; 3 two missed days (days 30 and 31); 4 meter replaced on day 60; 5 water in oil on some days; every tank battery hauls when a tank passes about 70% full; battery 1 has a day with two tickets; battery 6 closed through the end of last month.

- [ ] **Step 1: Write the failing tests**

```csharp
// DemoGaugingPlanBuilderTests
Two_builds_are_identical()
A_batterys_plan_does_not_depend_on_the_other_batteries()
Every_gauge_is_a_valid_height_within_the_tanks_capacity_and_none_is_in_the_future()
Meter_readings_never_decrease_except_at_the_replacement()
Every_named_case_is_present()
The_plan_holds_together_whatever_day_it_is_built()                  // seven dates, as for the detail plan
// DemoGaugingTests
Load_fills_wells_detail_and_gauging_and_results_match_a_rebuild()
Daily_oil_is_never_negative_and_is_in_line_with_the_wells_on_the_battery()
The_named_cases_read_back_through_the_sheet()
Add_gauging_completes_a_tenant_loaded_before_this_stage()
Add_gauging_twice_is_refused()
```

- [ ] **Step 2: Run** `dotnet test --filter "DemoGauging"`. Expected: FAIL.
- [ ] **Step 3: Implement.** Use `ILoadSession` once per battery.
- [ ] **Step 4: Run** `dotnet test`. Expected: all PASS. The wells-plan hash test must still pass untouched.
- [ ] **Step 5: Commit** `feat: extend the demo data to gauging`.

### Task 7: App plumbing, lists and battery equipment

**Files:**
- Create: `react/src/features/gauging/{api.ts,heights.ts,heights.test.ts,math.ts,math.test.ts,testData.ts}`, `react/src/features/setup/{BatteryEquipmentPage.tsx,TankDialog.tsx,StrapTableDialog.tsx,MeterDialog.tsx,BatteryEquipmentPage.test.tsx}`
- Modify: `react/src/features/setup/{api.ts,lists.ts,BatteriesPage.tsx,testData.ts,ListsPage.test.tsx}`, `react/src/routes/router.tsx`, `react/src/test/render.tsx`, `react/src/lib/api/errors.ts`

**Interfaces:**
- Produces:
  - `heights.ts`: `parseHeight(text: string): number | null` (inches; accepts `12 6.5`, `12'6 1/2"`, `12-6.25`, and a bare number of 50 or more as inches, below 50 as feet), `formatHeight(inches: number): string` (`12' 6 1/2"`), `isQuarter(inches)`.
  - `math.ts`: `tankBarrels(height, barrelsPerInch, rows?)`, `productTotal(parts)`, `round2` — the same rules as Task 1, with the same test cases.
  - `api.ts`: types for every DTO of Tasks 2 and 5; `useBatteryEquipment(id)`, tank, strap-table and meter mutations; `useGaugingBatteries(date, routeId?, filter?)`, `useSheet(id, date)`, `useSaveSheet(id, date)`, `useCloseBattery(id)`, `useRecalculateBattery(id)`.
  - Route `/setup/batteries/$batteryId`; the three new lists on Setup, Lists.

- [ ] **Step 1: Write the failing tests**

```ts
// heights.test.ts
it('reads feet and inches in the ways people type them')      // '12 6.5' 150.5; `12'6 1/2"` 150.5; '12-6.25' 150.25; '12' 144; '150' 150; '0' 0
it('returns null for what it cannot read or what is off the quarter inch')
it('formats inches as feet, inches and quarters')             // 150.5 -> 12' 6 1/2"; 144 -> 12' 0"; 0.25 -> 0' 0 1/4"
// math.test.ts: the Task 1 TankTable and ProductParts cases
// BatteryEquipmentPage.test.tsx
it('lists tanks and meters with their settings')
it('adds and edits a tank, and shows a name refusal beside the name')
it('takes strap rows pasted from a spreadsheet and shows them before saving')   // tab or comma separated; feet-inches or inches
it('refuses pasted rows that are out of order, saying which row')
it('adds a meter with product, counts and type')
it('says a tank with entries cannot be deleted and offers to make it inactive')
it('hides changes without the setup permission')
// ListsPage.test.tsx
it('offers meter types, purchasers and transporters, and run ticket dispositions')
```

- [ ] **Step 2: Run** `npm test`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add battery equipment and the gauging API layer to the app`.

### Task 8: The gauging battery list

**Files:**
- Create: `react/src/features/gauging/{GaugingPage.tsx,GaugingPage.test.tsx,search.ts}`
- Modify: `react/src/components/layout/AppLayout.tsx` (menu item "Gauging" for `WellStrap.Gauging`), `router.tsx`, `render.tsx`

**Interfaces:**
- Produces: route `/gauging` with search `{ date?, route?, filter? }` (`parseGaugingSearch`; date after today dropped); rows link to `/gauging/$batteryId/$date`.

- [ ] **Step 1: Write the failing tests**

```tsx
it('lists batteries for today with their state and production')
it('groups by route when batteries have routes')
it('moves a day back and forward, never past today, and keeps the date in the address')
it('filters by route and by text')
it('marks closed batteries')
it('links each battery to its sheet for the date shown')
it('says so when there are no batteries, with a link to Setup for those who may')
it('shows the Gauging menu item only with the permission')
```

- [ ] **Step 2: Run** `npm test -- Gauging`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the gauging battery list`.

### Task 9: The entry sheet

**Files:**
- Create: `react/src/features/gauging/{SheetPage.tsx,TankRows.tsx,MeterRows.tsx,TicketRows.tsx,DirectRow.tsx,DaySummary.tsx,sheetState.ts,sheetState.test.ts,SheetPage.test.tsx}`
- Modify: `router.tsx`, `render.tsx`

**Interfaces:**
- Consumes: `useSheet`, `useSaveSheet`, `heights.ts`, `math.ts`.
- Produces:
  - `sheetState.ts`: `initialState(sheet)`, `changes(sheet, state): SaveSheetInput` (only what differs; a cleared row becomes `remove`), `liveProduction(sheet, state)` (oil, water, gas with parts, from the typed values and the sheet's previous-day figures), `isDirty(sheet, state)`.
  - Route `/gauging/$batteryId/$date`.

- [ ] **Step 1: Write the failing tests**

```ts
// sheetState.test.ts
it('sends nothing when nothing changed')
it('sends only the rows that changed and marks cleared rows for removal')
it('works out the day live exactly as the server does for a worked example')
it('treats a first gauge as opening stock in the live figure')
// SheetPage.test.tsx
it('shows each tank with yesterday beside today, and each meter with its last reading')
it('reads heights typed as feet and inches or as inches and shows them back')
it('updates the day as values are typed, with the parts laid out')
it('fills a tank row with "Same as yesterday"')
it('moves through every cell in reading order with Tab')
it('saves only what changed and shows the server\'s figures afterwards')
it('shows a refusal beside the row it is about and keeps what was typed')
it('says the sheet changed underneath and offers to reload')
it('adds, edits and removes run tickets, by heights or by barrels')
it('marks estimates "est." and flags a negative figure')
it('is read-only on a closed day and says through when')
it('asks before leaving with unsaved changes')
it('moves to the previous and next day for the same battery, never past today')
it('hides entry without the enter permission')
```

- [ ] **Step 2: Run** `npm test -- Sheet sheetState`. Expected: FAIL.
- [ ] **Step 3: Implement.** Height cells are text inputs with `inputMode="decimal"`; the formatted height shows under the cell while typing.
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the gauge entry sheet`.

### Task 10: Close, recalculate, demo button, guide

**Files:**
- Modify: `react/src/features/setup/BatteryEquipmentPage.tsx` (+ test): "Closed through" with Close permission, "Recalculate this battery"; `react/src/features/demo-data/{api.ts,DemoDataPage.tsx,DemoDataPage.test.tsx}`: "Add demo gauging"; `docs/operations/first-run.md` (step 12); `docs/superpowers/specs/2026-12-07-wellstrap-design.md` (stage table: 3A and 3B; close the triggers open item for gauging)

- [ ] **Step 1: Write the failing tests**

```tsx
it('sets and clears "closed through" with the close permission, and hides it without')
it('recalculates a battery after asking')
it('offers "Add demo gauging" when the tenant has demo batteries without it')
it('shows progress and then links to the gauging list')
```

- [ ] **Step 2: Run** `npm test`. Expected: FAIL.
- [ ] **Step 3: Implement.** Guide step 12: upgrade and rebuild; Setup, Lists shows the three lists; load or add demo gauging; Gauging lists 12 batteries for yesterday, all done, and today not started; open the first battery's sheet for today, type gauges a little above yesterday's, watch the day's oil appear, save; open the direct-entry battery; open the battery with missed days and find "est."; the closed battery is read-only for last month; in Setup, Batteries, open a battery and see its tanks, a strap table and meters.
- [ ] **Step 4: Run** `npm test`, `npm run typecheck`, `npm run build`, `dotnet test`. Expected: all PASS.
- [ ] **Step 5: Commit** `feat: add closing, recalculation, demo gauging button and the first-run guide step`.
