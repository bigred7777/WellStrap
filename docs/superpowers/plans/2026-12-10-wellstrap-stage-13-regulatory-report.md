# Stage 13: Monthly Regulatory Production Report Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** For a month, a statement by regulatory ID and battery of oil and gas production, dispositions by the tenant's own codes and oil stock that balances, with a page that says what is not ready, three reports and a plain file.

**Architecture:** Nothing new is stored but the codes. A pure domain class, `RegulatoryRules`, turns a battery's stored days (battery daily production, meter daily volumes, run tickets, direct entry) and its completions' daily allocations into balanced lines; a domain reader, `RegulatoryReader`, loads those for a month and the caller's visible completions and calls the rules; the month page, the three reports and the file all read through it, so they cannot disagree. Codes are a tenant list with pointers from meter-type and ticket-disposition list items.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-10-wellstrap-stage-13-regulatory-report-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository, and no file or commit names it.
- No agency, form or state is named in code, copy or docs; the codes are "disposition codes".
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- No new permission and no change to `StarterRoles`. Month page, reports and file: Reports and Production. Codes and list-item codes: Setup.
- A line is (battery, regulatory ID). ID = completion's, else well's, else lease's, trimmed; none → the line `NoId`. A battery day with figures and no allocation → the line `NotAllocated`.
- Oil dispositions of a battery day: each Counted oil meter volume (+) and Deducted (−) under its meter type's oil code; each run ticket from an oil tank under its disposition's oil code; `OilDirect` under the oil code with `TakesDirectEntry`. Gas: Counted/Deducted gas meters under the type's gas code; `GasDirect` under the gas code that takes it. Anything without a code → code `null` ("No code"). NotCounted meters and water are ignored.
- Sharing: a line's share of a day = sum of its completions' `OilShare` (oil dispositions and stock change) or `GasShare` (gas). Stock change of a day = `OilStock − OilPreviousStock`.
- Opening stock of a battery = `OilPreviousStock` of its first day in the month that has a row, else `OilStock` of its last row before the month, else 0. A line's opening = that × the line's share of the month's allocated oil on the battery; no allocated oil → all to `NotAllocated`.
- Closing = opening + shared stock changes. For every line: opening + production − all dispositions (coded and not) = closing, to within 0.0001.
- Carried unrounded; rounded to whole units, halves away from zero, only where shown. A total is the rounding of the sum.
- For a limited user a line is built only from the completions they can see, a note says the statement is partial, and `NotAllocated` lines are given only when the user can see every completion assigned to the battery in the month.
- At most one active code per product has `TakesDirectEntry`; setting it on one clears it on the other. A code on a list item cannot be deleted. Code unique per product, case-insensitive.
- Error codes `WellStrap:Regulatory:<Rule>` with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests` (forty-seven reports).
- An upgrade adds one table and four nullable columns and changes no existing row and no role.
- Tests first; each watched failing before its code. A later request's view is read in a fresh unit of work.

## Review Focus

1. Balance under awkward inputs: a deducted meter, a negative stock change, a ticket larger than the day's production, shares that change mid-month, a completion that moves battery mid-month, a day with production and no allocation, a month with no allocated oil at all.
2. Nothing dropped: ticket with no disposition, disposition with no code, meter with no type, type with a gas code and no oil code on an oil meter, an inactive code, direct entry when no code takes it, a completion with no ID at any level.
3. Agreement: the statement's production equals the well production reports' month totals and, summed over a battery's lines plus `NotAllocated`, the battery's own production and closing stock.
4. A limited user: no line, total, note or file row from a completion outside access; an ID shared by a visible and a hidden completion shows only the visible part and says partial; operator filter by hand.
5. Codes: two requests both marking direct entry; deleting a code in use; renaming a code's number to one that exists; a list item of another kind sent a code.

---

### Task 1: Regulatory rules

**Files:**
- Create: `src/...Domain/Regulatory/RegulatoryRules.cs`
- Test: `test/...Domain.Tests/Regulatory/RegulatoryRulesTests.cs`

**Interfaces — Produces:**
```csharp
public enum DispositionSource { Meter = 1, Ticket = 2, DirectEntry = 3 }
public record DayDisposition(bool IsOil, Guid? CodeId, DispositionSource Source, decimal Volume);
/// One battery day: stock before and after, and where that day's oil and gas went.
public record RegulatoryBatteryDay(DateOnly Date, decimal OilStock, decimal OilPreviousStock, IReadOnlyList<DayDisposition> Dispositions);
/// One completion's allocation on a battery day, with the key of the line it belongs to (the ID, or null for none).
public record RegulatoryWellDay(DateOnly Date, string? RegulatoryId, Guid CompletionId, decimal Oil, decimal Gas, decimal? OilShare, decimal? GasShare);
public enum LineKind { Id = 1, NoId = 2, NotAllocated = 3 }
public record DispositionTotal(bool IsOil, Guid? CodeId, decimal Meters, decimal Tickets, decimal Direct) { decimal Total; }
public record RegulatoryLine(LineKind Kind, string? RegulatoryId, IReadOnlyCollection<Guid> CompletionIds,
    decimal OilOpening, decimal OilProduction, decimal OilClosing, decimal GasProduction, IReadOnlyList<DispositionTotal> Dispositions)
{ decimal OilDispositions; decimal OilNoCode; decimal GasDispositions; decimal GasNoCode; }   // coded sums and the null-code sums
public static class RegulatoryRules {
    public static string? Key(string? completionId, string? wellId, string? leaseId);       // first non-blank, trimmed
    public static IReadOnlyList<RegulatoryLine> Lines(decimal batteryOpening, IReadOnlyList<RegulatoryBatteryDay> days, IReadOnlyList<RegulatoryWellDay> wellDays);
    public static decimal Whole(decimal value);                                                // halves away from zero
}
```
`Lines` orders: IDs by ordinal, then `NoId`, then `NotAllocated`; a line with nothing but zeros is left out.

- [ ] **Step 1: Write the failing tests.** `Key_takes_the_first_id_that_is_not_blank`; `One_lease_on_a_battery_gets_everything_and_balances` (opening 400; two days; day 1 stock 400→460, ticket 0, production 60; day 2 stock 460→300, ticket 180 under code T, production 20; → opening 400, production 80, dispositions 180, closing 300); `Two_ids_share_each_day_by_that_days_shares` (shares 0.75/0.25 on day 1 and 0.5/0.5 on day 2; each line balances; closings add to the battery's stock); `A_deducted_meter_is_a_negative_disposition_and_the_line_still_balances`; `Gas_meters_and_direct_entry_are_dispositions_and_equal_gas_production`; `A_day_without_allocation_goes_to_not_allocated` (and the battery still adds up); `Opening_stock_goes_to_not_allocated_when_no_oil_was_allocated`; `Production_with_no_id_is_its_own_line`; `No_code_is_kept_apart_from_coded_volumes_by_source`; `An_empty_line_is_left_out`; `Whole_rounds_halves_away_from_zero` (2.5 → 3, −2.5 → −3). Every balancing test asserts `opening + production − dispositions − noCode == closing` within 0.0001 for every line.
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter FullyQualifiedName~RegulatoryRules`. Expected: FAIL, type not defined.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter. Expected: PASS.
- [ ] **Step 5: Commit** "Regulatory rules".

### Task 2: Disposition codes and where they are given

**Files:**
- Create: `src/...Domain.Shared/Regulatory/RegulatoryConsts.cs` (`enum DispositionProduct { Oil = 1, Gas = 2 }`, lengths: code 4, name 60, district 10, permit 20); `src/...Domain/Regulatory/DispositionCode.cs`; `src/...Application.Contracts/Regulatory/DispositionCodeDtos.cs`; `src/...Application/Regulatory/DispositionCodesAppService.cs`
- Modify: `ListItem` (`Guid? OilDispositionCodeId`, `Guid? GasDispositionCodeId`), its DTOs and the lists app service (codes accepted only for `MeterType`, and the oil one for `RunTicketDisposition`; otherwise refused); `Lease` (`RegulatoryDistrict`) and `Battery` (`ComminglePermit`) with their DTOs and services; DbContext; `DefaultListsDataSeedContributor` (the design's twelve oil and nine gas codes, once per tenant through a setting, as expense items are); error codes; `en.json`; guards; routes
- Create: migration `AddDispositionCodes`
- Test: `test/...Tenancy.Tests/Regulatory/DispositionCodesTests.cs`

**Interfaces — Produces:**
```csharp
public class DispositionCode : AuditedAggregateRoot<Guid>, IMultiTenant { DispositionProduct Product; string Code; string Name; bool IsActive; int SortOrder; bool TakesDirectEntry; }
public interface IDispositionCodesAppService {   // /api/app/disposition-codes; reading needs Wells, changing needs Setup
    Task<ListResultDto<DispositionCodeDto>> GetListAsync();            // each with InUse
    Task<DispositionCodeDto> CreateAsync(SaveDispositionCodeDto input);
    Task<DispositionCodeDto> UpdateAsync(Guid id, SaveDispositionCodeDto input);
    Task DeleteAsync(Guid id);
}
```
Codes: `DuplicateCode` (Data Code), `CodeInUse`, `UnknownCode`, `WrongProduct` (an oil code sent as a gas code or the reverse), `CodeNotAllowedHere` (a code on a list of another kind).

- [ ] **Step 1: Write the failing tests:** `A_new_tenant_has_the_common_codes_with_one_taking_direct_entry_for_each_product`; `A_code_is_unique_for_its_product_whatever_its_case_and_the_same_number_may_be_oil_and_gas`; `Marking_a_code_for_direct_entry_takes_the_mark_from_the_other`; `A_code_on_a_list_item_cannot_be_deleted_and_can_be_made_inactive`; `A_meter_type_keeps_an_oil_and_a_gas_code_and_a_ticket_disposition_an_oil_one`; `A_gas_code_as_an_oil_code_is_refused_and_so_is_a_code_on_another_list`; `A_lease_keeps_its_district_and_a_battery_its_permit`; Setup needed to change, and reading allowed with Wells.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DispositionCodesTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** migration, `Open` guard entries, route pins.
- [ ] **Step 4: Run** the filter plus `EveryServiceMethod`, `ApiRoutes`, `Lists`, `Lease`, `Batter`. Expected: PASS.
- [ ] **Step 5: Commit** "Disposition codes".

### Task 3: The reader, the month and the file

**Files:**
- Create: `src/...Domain/Regulatory/RegulatoryReader.cs`; `src/...Application.Contracts/Regulatory/RegulatoryDtos.cs`; `src/...Application/Regulatory/RegulatoryAppService.cs`
- Modify: error codes, `en.json`, guards, routes
- Test: `test/...Tenancy.Tests/Regulatory/RegulatoryTestBase.cs`, `RegulatoryMonthTests.cs`, `RegulatoryFileTests.cs`

**Interfaces — Produces:**
```csharp
public record RegulatoryBatteryMonth(Guid BatteryId, IReadOnlyList<RegulatoryLine> Lines, bool Partial);
public record RegulatoryMonth(DateOnly First, DateOnly Last, IReadOnlyList<RegulatoryBatteryMonth> Batteries,
    IReadOnlyList<(Guid BatteryId, DateOnly Date)> DaysNotClosed, IReadOnlyList<(Guid BatteryId, DateOnly Date)> DaysNotAllocated,
    IReadOnlyList<UncodedVolume> Uncoded);                       // (BatteryId, IsOil, Source, what: meter/type/ticket/disposition names, Volume)
public class RegulatoryReader : DomainService {
    /// visibleCompletionIds null = everything; batteryIds = the batteries to read
    Task<RegulatoryMonth> ReadAsync(int year, int month, IReadOnlyCollection<Guid> batteryIds, IReadOnlySet<Guid>? visibleCompletionIds);
}
public interface IRegulatoryAppService {   // /api/app/regulatory; Reports and Production
    Task<RegulatoryMonthDto> GetMonthAsync(GetRegulatoryMonthDto input);      // Year, Month, OperatorId?
    Task<IRemoteStreamContent> GetFileAsync(GetRegulatoryMonthDto input);      // text/csv, name regulatory-YYYY-MM.csv
}
```
`RegulatoryMonthDto`: `Lines` (district, regulatory ID or null, kind, lease-or-well label, class name or "Mixed", battery id and name, commingle permit, oil opening/production/dispositions/noCode/closing, gas production/dispositions/noCode, all whole), `Totals`, `Checks` (days not closed by battery with dates; oil and gas with no code by source with a label and volume; wells producing with no ID; battery days not allocated), `IsPartial`, `Codes` (the active codes, for column headings).

The label of a line: one lease → the lease's name; one well → the well's name; several leases → "Several leases". District: the lease's, or "Mixed". A ticket's barrels come from `GaugingRules.TicketBarrels`, as the battery day's did. The file: design section 10; text fields quoted when they hold a comma or a quote; `NoId` as "No regulatory ID", `NotAllocated` as "Not allocated".

- [ ] **Step 1: Write `RegulatoryTestBase`** on `NetTestBase` (two wells, one battery, first ten days of last month): helpers to give a meter type and a ticket disposition a code, to add a counted gas meter, a deducted oil meter and run tickets, and `MonthAsync()`. Then the failing tests.
  - `RegulatoryMonthTests`: `One_id_for_both_wells_is_one_line_that_balances_and_matches_the_battery`; `Each_well_its_own_id_gives_two_lines_that_add_to_the_battery`; `The_id_falls_back_from_completion_to_well_to_lease_and_none_is_listed`; `Production_equals_the_well_production_report_for_the_month`; `A_ticket_with_no_disposition_and_a_type_with_no_code_are_no_code_and_are_listed_in_the_checks`; `An_inactive_code_still_reports`; `Direct_entry_goes_to_the_code_that_takes_it_or_to_no_code`; `A_completion_that_moved_battery_mid_month_is_on_both_batteries`; `Days_not_closed_and_days_not_allocated_are_counted`; `Figures_are_rounded_at_the_end`; `A_limited_user_gets_only_their_lines_a_partial_note_and_no_not_allocated_line`; `An_operator_filter_keeps_only_that_operators_batteries`; permissions (Reports and Production both needed).
  - `RegulatoryFileTests`: `The_file_has_a_column_for_every_active_code_and_the_months_figures`; `A_name_with_a_comma_is_quoted`; `A_limited_users_file_has_only_their_lines`.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~Tenancy.Regulatory`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** guard and route entries.
- [ ] **Step 4: Run** the filter plus `EveryServiceMethod`, `ApiRoutes`. Expected: PASS.
- [ ] **Step 5: Commit** "Regulatory month and file".

### Task 4: Reports

**Files:**
- Create: `src/...Application/Reports/Regulatory/RegulatoryReports.cs`
- Modify: `ReportGroup` (`Regulatory = 8`), React `reports/api.ts`, `ReportsPage.tsx`; `EveryReportTests`; `ReportTestBase.SeedEverythingAsync` (a code on a meter type and a ticket disposition)
- Test: `test/...Tenancy.Tests/Reports/RegulatoryReportsTests.cs`

Reports (Reports and Production; dates: one month; usual filters, read through `RegulatoryReader` with the run's visible completions and batteries): `regulatory-oil`, `regulatory-gas`, `regulatory-dispositions`, columns as the design's section 10, numbers whole, totals on the volume columns, and the month's checks as report notes. A filter that narrows wells makes the statement partial and the note says so.

- [ ] **Step 1: Write the failing tests:** each report's rows equal `IRegulatoryAppService.GetMonthAsync` for the same month; `Dispositions_by_code_has_a_line_for_no_code`; notes carry the checks; a limited user sees only their lines; the list shows forty-seven reports and a Regulatory group.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~RegulatoryReports`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter plus `EveryReport`, `ReportEngine`, and `npm test -- reports`. Expected: PASS.
- [ ] **Step 5: Commit** "Regulatory reports".

### Task 5: Screens

**Files:**
- Create: `react/src/features/setup/{dispositionCodes.ts, DispositionCodesPage.tsx}`; `react/src/features/reports/regulatory/{api.ts, RegulatoryMonthPage.tsx, testData.ts}`; tests beside them
- Modify: the Setup list page and its api for Meter types and Run ticket dispositions (code columns and pickers); lease and battery dialogs (district, permit); `SetupLayout.tsx`; `ReportsPage.tsx` (a link to the month page at the head of the Regulatory group); `router.tsx` (`/reports/regulatory`, `/setup/disposition-codes`); `test/render.tsx`; `lib/api/errors.ts`

- [ ] **Step 1: Write the failing tests.** Codes page: two tables, the Direct entry badge, add (product, code, name, the mark with its "takes it from" hint), edit, delete only when not in use, a duplicate shown beside Code. List pages: a meter type row shows both codes and saves them; a ticket disposition one; other lists show no code column. Month page: month and operator pickers kept in the address; the four checks with counts, each opening its list; the statement rows and totals of the mockup; "none" for no ID; a partial note; links to the three reports with the month; Download file asks for the file with the same month and operator; nothing without Reports.
- [ ] **Step 2: Run** `npm test -- regulatory DispositionCodes ListPage`. Expected: FAIL, modules missing.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test`, `npx tsc -b`, then `git checkout react/tsconfig.tsbuildinfo`. Expected: all pass.
- [ ] **Step 5: Look at it:** screenshots of the month page and the codes page from rendered HTML against the mockups; fix what is off.
- [ ] **Step 6: Commit** "Regulatory screens".

### Task 6: Demo data

**Files:**
- Create: `src/...Domain/DemoData/DemoRegulatoryLoader.cs`
- Modify: `IDemoDataAppService` (`CanAddRegulatory`, `AddRegulatoryAsync` → `POST /api/app/demo-data/regulatory`), `DemoDataAppService` (a full load includes it), React `demo-data/api.ts` and `DemoDataPage.tsx`, routes
- Test: `test/...Tenancy.Tests/DemoData/DemoRegulatoryTests.cs`, `DemoDataPage.test.tsx`

The button: gives each meter type and ticket disposition without a code a code by its name (sales → pipeline or transmission line, fuel → lease or field fuel, flare → flared, vent → vented; sale → truck, skim → skim, disposal → tank cleaning), leaves "Other" without one on purpose, gives demo leases with no district a made-up two-digit district and no regulatory ID a made-up five-digit one, and a made-up permit to demo batteries serving more than one lease. `CanAddRegulatory` is true while a demo lease has no district. A second press changes nothing already set.

- [ ] **Step 1: Write the failing tests:** after a demo load last month's statement has lines for every demo lease, each balancing; oil with no code is listed only when a ticket used "Other" or had none; a tenant that set its own code on a meter type keeps it; a second press changes nothing; nothing written with no demo wells.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~DemoRegulatory`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter plus `ApiRoutes` and `npm test -- DemoData`. Expected: PASS.
- [ ] **Step 5: Commit** "Demo regulatory setup".

### Task 7: Guide and wrap-up

**Files:**
- Modify: `docs/operations/first-run.md` (step 23), the parent design's stage table (row 13) and open items, the stage 13 design ("As built"), `docs/mockups/stage-13/README.md` ("What was built differently")

- [ ] **Step 1: Write the docs.**
- [ ] **Step 2: Check** `dotnet ef migrations has-pending-model-changes` (Expected: no changes), and that the repository, outside `.git`, names neither the research database nor any agency (Expected: nothing).
- [ ] **Step 3: Run everything alone, with no file edited meanwhile:** `dotnet test` (Expected: all pass), then `npm test`, `npx tsc -b`, `npm run build` (Expected: all pass).
- [ ] **Step 4: Commit** "Stage 13 guide and notes".
