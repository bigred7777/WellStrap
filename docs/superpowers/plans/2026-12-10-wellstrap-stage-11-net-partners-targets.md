# Stage 11: Net Production, Partners and Targets Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A well's production reads gross or net, a well lists its partners, a completion carries daily targets, and six reports set production against interests and targets.

**Architecture:** Nothing calculated is stored. A pure domain class, `NetRules`, turns a stored daily allocation and a completion's interests into net volumes, and a day's target into a range total; every screen and report calls it. Partners are a tenant list (`Partner`) and a link record (`WellPartner`). A target is its own record (`ProductionTarget`) on a completion, kept free of overlaps by `TargetManager`. The production service's well DTOs gain net and target figures beside the gross ones, so the Gross and Net switch is a choice of columns in React and never a second calculation. Six reports join the stage 8 engine in existing groups.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-10-wellstrap-stage-11-net-partners-targets-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- No new permission and no change to `StarterRoles`. Interests and partners: Wells to see, Edit wells to change, Setup to keep the partner list. Targets and net volumes: Wells and Production to see, Edit wells to change targets. Reports: Reports plus Production (four) or Wells (two).
- Net oil = oil × net oil interest; net gas = gas × net gas interest; net water = water × working interest. A missing interest gives null, never zero and never the gross figure.
- Net is worked out per stored day and summed; nothing net is stored.
- A day's target: the covering target's figure; with none, 0 when the completion's status that day is not producing, else null.
- A target over a range counts only days on which the completion has a `WellDailyAllocation` row.
- Difference = production − target. Percent = production ÷ target × 100 to one decimal, null when the target is 0 or null. Percent in a subtotal or total comes from the summed production and target.
- A completion's targets never overlap. Target figures are `decimal(8,2)`: 0 to 999,999.99, at most two decimals. Interests are fractions 0 to 1.
- Error codes `WellStrap:Partners:<Rule>` and `WellStrap:Targets:<Rule>` with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests`.
- An upgrade adds three tables and changes no existing row and no role.
- Tests first; a test is watched failing before its code is written. A test of what a later request sees reads in a fresh unit of work.

## Review Focus

1. A missing interest anywhere a net figure appears: the tab's months, days and recent days, each report, each subtotal and total. Blank, never zero, never gross, and counted in the "left out" line.
2. Target and production over the same days: an unallocated day, a shut-in day, a month in progress, a range crossing a target's start or end, a completion that changed battery mid-month.
3. Overlaps sent by hand: a target wholly inside another, one starting the same day, an open-ended one before a later one, an edit that moves a target onto its neighbour, an end before its start.
4. A limited user: partners, targets and net volumes of a well outside their access through every method and report; the Setup page's count of wells; a partner id or target id of such a well sent by hand through a well they can see.
5. Totals: a percent in a subtotal from sums, a zero target, a completion with some days targeted and some not, net totals that leave completions out and say how many.

---

### Task 1: Net rules

**Files:**
- Create: `src/...Domain/Production/NetRules.cs`
- Test: `test/...Domain.Tests/Production/NetRulesTests.cs`

**Interfaces — Produces:**
```csharp
public record Interests(decimal? Working, decimal? NetOil, decimal? NetGas);
public record Volumes(decimal? Oil, decimal? Water, decimal? Gas);     // also used for targets
public static class NetRules {
    public static Volumes Net(Volumes gross, Interests interests);      // each null when its volume or its interest is null
    public static Volumes? DayTarget(Volumes? covering, bool isProducing); // covering ?? (isProducing ? null : zeros)
    public static Volumes Sum(IEnumerable<Volumes?> days);               // null + figures = the figures; all null = null
    public static (decimal? Difference, decimal? Percent) Against(decimal? production, decimal? target);
    public static string? MissingInterests(Interests interests);        // "net oil", "net gas and working", ... or null
}
```

- [ ] **Step 1: Write the failing tests.** `Net_multiplies_each_volume_by_its_own_interest` (162.40, 498.60, 338 at 1, 0.825, 0.825 → 133.98, 498.60, 278.85 after rounding to 2); `A_missing_interest_or_volume_gives_null_not_zero`; `A_day_without_a_target_is_zero_only_when_not_producing`; `A_day_with_a_target_keeps_it_when_not_producing`; `A_sum_skips_blank_days_and_is_null_when_all_are_blank`; `Against_gives_difference_and_percent_and_no_percent_for_a_zero_or_blank_target` (133.98 vs 136.125 → −2.145, 98.4; 5 vs 0 → 5, null; 5 vs null → null, null).
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter FullyQualifiedName~NetRules`. Expected: FAIL, `NetRules` not defined.
- [ ] **Step 3: Implement.** Net is not rounded inside `NetRules`; callers round sums for display.
- [ ] **Step 4: Run again.** Expected: PASS.
- [ ] **Step 5: Commit** "Net rules".

### Task 2: Partners

**Files:**
- Create: `src/...Domain/Partners/Partner.cs` (Partner, WellPartner); `src/...Domain.Shared/Partners/PartnerConsts.cs`; `src/...Application.Contracts/Partners/PartnerDtos.cs`; `src/...Application/Partners/PartnersAppService.cs`
- Modify: DbContext (`WsPartners`, `WsWellPartners`, unique index on well + partner, interest `decimal(9,8)`), `WellDetailCleaner` (a well's partner links go with it), error codes, `en.json`, `EveryServiceMethodTests`, `ApiRoutesTests`
- Create: migration `AddPartners`
- Test: `test/...Tenancy.Tests/Partners/PartnersTests.cs`

**Interfaces — Produces:**
```csharp
public class Partner : AuditedAggregateRoot<Guid>, IMultiTenant { string Name (80, unique per tenant, case-insensitive); string? Contact (80); string? Phone (30); string? Email (120); string? Address (400); string? Notes (2000); bool IsActive; }
public class WellPartner : AuditedAggregateRoot<Guid>, IMultiTenant { Guid WellId; Guid PartnerId; decimal? WorkingInterest; string? Comment (255); }
public interface IPartnersAppService {            // routes under /api/app/partners
    Task<ListResultDto<PartnerDto>> GetListAsync(bool includeInactive = false);   // Wells; PartnerDto.WellCount counts visible wells only
    Task<PartnerDto> CreateAsync(SavePartnerDto input);                             // Setup
    Task<PartnerDto> UpdateAsync(Guid id, SavePartnerDto input);                    // Setup
    Task DeleteAsync(Guid id);                                                      // Setup; refused when in any well of the tenant
    Task<WellPartnersDto> GetForWellAsync(Guid id);                                 // Wells; id is the well's
    Task<WellPartnersDto> AddToWellAsync(Guid id, SaveWellPartnerDto input);        // Edit wells
    Task<WellPartnersDto> UpdateInWellAsync(Guid id, Guid wellPartnerId, SaveWellPartnerDto input);
    Task<WellPartnersDto> RemoveFromWellAsync(Guid id, Guid wellPartnerId);
}
public class WellPartnersDto { List<WellPartnerDto> Items; decimal? TotalWorkingInterest; bool IsOver; }   // IsOver: total > 1
```
Codes: `DuplicateName`, `InUse`, `AlreadyInWell`, `UnknownPartner`, `InactivePartner` (adding one; keeping one already there is allowed), `InterestOutOfRange`.

- [ ] **Step 1: Write the failing tests:** list CRUD with duplicate name and in-use delete; `A_wells_partners_are_listed_with_their_total` (0.625 + 0.25 + 0.125 = 1, not over; a fourth of 0.04 makes it over and still saves); twice in a well refused; an inactive partner refused on add and kept on edit; interest of 1.5 and −0.1 refused; `Without_edit_wells_partners_are_read_only`; `Without_setup_the_list_is_read_only`; `A_limited_user_has_partners_only_on_their_wells` (not found for a well outside; a `wellPartnerId` of another well through their own is not found; `WellCount` counts only visible wells); `Deleting_a_well_removes_its_partner_links`.
- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~PartnersTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** add the migration, the guard entries (`GetListAsync`, list changes open; well methods by well id) and the routes.
- [ ] **Step 4: Run** the filter again plus `EveryServiceMethod` and `ApiRoutes`. Expected: PASS.
- [ ] **Step 5: Commit** "Partners: the list and a well's partners".

### Task 3: Targets

**Files:**
- Create: `src/...Domain/Production/ProductionTarget.cs`, `TargetManager.cs`, `TargetReader.cs`; `src/...Application.Contracts/Production/TargetDtos.cs`; `src/...Application/Production/TargetsAppService.cs`
- Modify: DbContext (`WsProductionTargets`, index on completion + start), `WellDetailCleaner` and completion deletion (targets go with them), error codes, `en.json`, guards, routes
- Create: migration `AddProductionTargets`
- Test: `test/...Tenancy.Tests/Production/TargetsTests.cs`

**Interfaces — Produces:**
```csharp
public record TargetValues(DateOnly From, DateOnly? To, decimal? Oil, decimal? Water, decimal? Gas, string? Comment = null);
public class ProductionTarget : AuditedAggregateRoot<Guid>, IMultiTenant { Guid WellId; Guid CompletionId; DateOnly From; DateOnly? To; decimal? Oil, Water, Gas; string? Comment; bool Covers(DateOnly day); }
public class TargetManager : DomainService {
    Task<ProductionTarget> AddAsync(Completion completion, TargetValues values);   // cuts short an earlier target that runs into it
    Task UpdateAsync(ProductionTarget target, TargetValues values);                 // checked before anything is set; never cuts a neighbour
    Task DeleteAsync(ProductionTarget target);
    Task<DateOnly?> WouldEndEarlierAsync(Guid completionId, DateOnly from);         // the start of the target a new one would cut, for the dialog's note
}
public class TargetReader : DomainService {   // for the production service and the reports
    Task<ILookup<Guid, ProductionTarget>> OfCompletionsAsync(IReadOnlyCollection<Guid> completionIds);
    static Volumes? Covering(IEnumerable<ProductionTarget> targets, DateOnly day);
}
public interface ITargetsAppService {          // routes under /api/app/targets; needs Wells and Production
    Task<ListResultDto<TargetDto>> GetForWellAsync(Guid id);                        // id is the well's; newest first
    Task<TargetDto> CreateAsync(Guid id, SaveTargetDto input);                      // id is the completion's; Edit wells
    Task<TargetDto> UpdateAsync(Guid id, SaveTargetDto input);                      // id is the target's
    Task DeleteAsync(Guid id);
}
```
Codes: `EndBeforeStart`, `NothingGiven`, `OutOfRange`, `TooFine`, `Overlaps` (Data: `From`, `To` of the one in the way), `SameStart`.

- [ ] **Step 1: Write the failing tests:** `A_new_target_ends_the_open_one_before_it` (open from Sep 1; add from Jan 1 next year → the first ends Dec 31); `A_new_target_cuts_one_that_runs_past_its_start`; `A_target_that_would_overlap_a_later_one_is_refused` (wholly inside; open-ended before a later one; same start → `SameStart`); `An_edit_never_moves_onto_a_neighbour_and_a_refused_edit_changes_nothing` (read in a fresh unit of work); `Figures_are_checked` (none given, negative, 1,000,000, 1.005, end before start); `Covering_finds_the_days_target` (first day, last day, the day after, a gap); permissions (no Production: nothing answers; no Edit wells: read only); a limited user (not found for a well, a completion and a target outside); deleting a completion and a well removes targets.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~TargetsTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement,** migration, guard entries (`"well"`, `"completion"`, and a new `"target"` id seeded in the guard's world), routes.
- [ ] **Step 4: Run** the filter plus `EveryServiceMethod` and `ApiRoutes`. Expected: PASS.
- [ ] **Step 5: Commit** "Production targets".

### Task 4: Net and target on the well's production

**Files:**
- Modify: `ProductionDtos.cs`, `ProductionAppService.cs` (`GetForWellAsync`, `GetWellMonthAsync`), `ApiRoutesTests` (unchanged routes)
- Test: `test/...Tenancy.Tests/Production/NetProductionTests.cs`

**Interfaces — Produces** (added properties; existing ones unchanged):
```csharp
WellProductionCompletionDto: decimal? WorkingInterest, NetOilInterest, NetGasInterest; string? MissingInterests; bool HasTargets
WellVolumesDto (so WellDayDto too): decimal? NetOil, NetWater, NetGas
WellMonthDto: decimal? NetOil, NetWater, NetGas; decimal? OilTarget, NetOilTarget; decimal? OilDifference, OilPercent, NetOilDifference, NetOilPercent; int DaysWithoutTarget
```
A month's net is the sum of its days' net rounded to 2. A month's oil target is `NetRules.Sum` of `DayTarget` over the month's allocated days.

- [ ] **Step 1: Write the failing tests:** `The_mockups_month_reads_the_same_gross_and_net` (a completion at 1 / 0.825 / 0.825, thirty allocated days whose oil sums to 162.40 with a 5.5 target → net 133.98, target 165.00 and 136.13, difference −2.60 and −2.15 (to 2), percent 98.4 both; the month's net equals the sum of that month's `GetWellMonthAsync` days' net); `A_completion_without_interests_has_blank_net_and_says_which` (net oil missing only: net water present, `MissingInterests` "net oil and net gas"); `The_target_counts_only_allocated_days` (a month with two unallocated days; a shut-in week with rows of nothing counts); `A_day_without_a_target_counts_as_zero_only_when_not_producing` and `DaysWithoutTarget`; `A_month_with_no_target_has_blank_target_columns`; a limited user is still refused a well outside their access.
- [ ] **Step 2: Run** `--filter FullyQualifiedName~NetProductionTests`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** with `NetRules` and `TargetReader`.
- [ ] **Step 4: Run** the filter and `FullyQualifiedName~Production`. Expected: PASS.
- [ ] **Step 5: Commit** "Net volumes and targets on a well's production".

### Task 5: Screens

**Files:**
- Create: `react/src/features/setup/PartnersPage.tsx` (+ test), `partners.ts`; `react/src/features/wells/PartnersCard.tsx` (+ test), `WellPartnerDialog.tsx`; `react/src/features/wells/detail/TargetsCard.tsx` (+ test), `TargetDialog.tsx`, `targets.ts`
- Modify: `SetupLayout.tsx`, `router.tsx`, `test/render.tsx`, `WellOverviewPage.tsx` (card under the completions), `ProductionTab.tsx` and its test (switch, net columns, target columns, interests line, Targets card), `production/api.ts`, `lib/api/errors.ts`

- [ ] **Step 1: Write the failing tests.** Partners page: columns Name, Contact, Phone, Email, Wells, State, Actions; create sends trimmed fields with nulls; duplicate name beside the field; in-use delete shows the sentence. Partners card: rows with percentages (0.625 → "62.5%"), total "100.0%", the over-100% warning only when `isOver`, no buttons without Edit wells, add sends `{ partnerId, workingInterest, comment }`, only active partners offered and a row's own inactive partner kept, remove asks first. Production tab: Gross by default; choosing Net puts `view=net` in the address, changes headings to "Net oil (bbl)" and values to the net fields, shows "Net at 82.5% of oil, 82.5% of gas and 100.0% of water"; a missing interest shows blank cells and "No net oil and net gas interest entered"; target columns only when a month has a target, following the switch, difference coloured with "−2.15 · 98.4%"; opening `?view=net` starts in Net. Targets card: newest first, "until changed" for an open one, Add opens a dialog whose note names the day an earlier target will end, save sends `{ from, to, oil, water, gas, comment }`, an `Overlaps` refusal is shown in words, Edit holds Delete, no buttons without Edit wells, hidden without Production (the tab is).
- [ ] **Step 2: Run** `npx vitest run src/features/setup/PartnersPage.test.tsx src/features/wells`. Expected: FAIL, modules missing.
- [ ] **Step 3: Build.** The switch only chooses which fields to show; no arithmetic in React beyond formatting.
- [ ] **Step 4: Run** the same and `npx tsc -b`. Expected: PASS, no errors.
- [ ] **Step 5: Commit** "Partners, targets and the Net switch on the well".

### Task 6: Reports

**Files:**
- Create: `src/...Application/Reports/WellProduction/NetAndTargetReports.cs`, `src/...Application/Reports/Wells/InterestReports.cs`
- Modify: `EveryReportTests` (forty-one; seeding a partner and a target in `SeedEverythingAsync`), report notes if the engine has no place for a line under a report (add `ReportContext.Notes` → `ReportResultDto.Notes`, shown under the table, printed and in the workbook)
- Test: `test/...Tenancy.Tests/Reports/NetAndTargetReportsTests.cs`, `react/src/features/reports` (a note under the table)

Reports: `net-production-monthly` (Month range; columns well, month, oil, net oil, gas, net gas, water, net water, WI %, NRI oil %, NRI gas %; totals on the six volumes; note counting completions with an interest missing); `production-against-target` (Range; option `gross`/`net`; columns as the mockup; only completions with a target on a counted day; percents in subtotals from sums); `targets` (Range; a target in force on some day of it); `missing-targets` (Range; option `targeted`/`all`; runs of days: from, to, days); `interests` (as of today; Wells group); `partners-by-well` (Wells group; a partner filter is an option list only if the engine has one for lists, otherwise left out and ledgered).

- [ ] **Step 1: Write the failing tests** with the Task 4 seed: the same November figures from `net-production-monthly` and from `production-against-target` in both options; a completion without interests is blank in net, left out of net totals, and counted in the note; subtotal percent from sums; missing-targets runs across a gap and a month boundary, both options; `targets` over a range touching only a target's last day; `interests` and `partners-by-well` rows and the well's total; without Production the four are neither listed nor run; a limited user's totals.
- [ ] **Step 2: Run** `--filter "FullyQualifiedName~NetAndTargetReports|FullyQualifiedName~EveryReportTests"`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the filter and `FullyQualifiedName~Reports`; `npx vitest run src/features/reports`. Expected: PASS.
- [ ] **Step 5: Commit** "Reports: net production, targets, interests and partners".

### Task 7: Demo data

**Files:**
- Create: `src/...Domain/DemoData/DemoPartnerPlan.cs`, `DemoPartnerPlanBuilder.cs`, `DemoPartnerLoader.cs`
- Modify: `IDemoDataAppService` (`CanAddPartners`, `AddPartnersAsync`), `DemoDataAppService` (full load adds them last), codes (`PartnersAlreadyLoaded`), routes, `DemoDataPage.tsx` and its test, `demo-data/api.ts`
- Test: `test/...Domain.Tests/DemoData/DemoPartnerPlanBuilderTests.cs`, `test/...Tenancy.Tests/DemoData/DemoPartnersTests.cs`

- [ ] **Step 1: Write the failing tests.** Builder (pure, from the wells and producing completions given, with each completion's recent daily oil, water and gas): the same plan for the same input in any order; twelve partners, one the operator; every well one to three partners; exactly two wells over 100%, some links with no interest, the rest adding to exactly 1; targets on about a fifth of producing completions, quarter periods that never overlap, a gap on some, one open-ended, figures with at most two decimals. Loader: a full load has them and `CanAddPartners` is false; a tenant loaded before adds them once and a second call is refused with `PartnersAlreadyLoaded`; a partner of the same name already there is used; no demo wells → `NoDemoWells`.
- [ ] **Step 2: Run** the two filters. Expected: FAIL to compile.
- [ ] **Step 3: Implement** through `IPartnersAppService`'s domain pieces and `TargetManager`, so no rule is bypassed; the button "Add demo partners and targets".
- [ ] **Step 4: Run** the filters, `ApiRoutes`, and `npx vitest run src/features/demo-data`. Expected: PASS.
- [ ] **Step 5: Commit** "Demo partners and targets".

### Task 8: Guide and wrap-up

- [ ] **Step 1:** Guide step 21 in `docs/operations/first-run.md` (upgrade, then a walk through Net, a target, partners, the reports, and a limited user). Mockup README "What was built differently". Spec "As built". Parent design: the stage table and open items.
- [ ] **Step 2:** `dotnet test` for the whole solution, alone, in the background, read to the end. `npm test`, `npx tsc -b`, `npm run build` (not while `dotnet test` runs). Expected: all pass.
- [ ] **Step 3:** Render and look at the Production tab in Net with targets, the Partners card, and Production against target.
- [ ] **Step 4:** Review the branch against the Review Focus; fix what is Critical or Important with a failing test first; ledger the rest.
- [ ] **Step 5: Commit** "Net, partners and targets: guide step 21 and as-built notes". Stop and ask before pushing.
