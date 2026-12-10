# Stage 10: Job Costs and AFE Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Each day of a well event's log carries cost lines; an event can carry an AFE and says how much is spent; three reports add costs up; and a permission decides who sees money.

**Architecture:** A cost line is its own record (`EventCost`) pointing at an event and one of its log days, so no event read can carry an amount by accident. `WellEvent` gains expense class, AFE number and AFE amount. A pure `JobCostTotals` adds lines up; nothing calculated is stored. One application service, `IJobCostsAppService`, is the only place amounts leave the server, and every method on it needs `WellStrap.JobCosts`. Expense items and service companies are two small tenant lists with their own service. Three reports join the stage 8 engine in a new group.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-10-wellstrap-stage-10-job-costs-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- Permissions: `WellStrap.JobCosts` ("Job costs") to see; `WellStrap.JobCosts.Edit` ("Edit job costs") to change. Both also need `WellStrap.Wells`. Edit job costs does not need Edit wells.
- No amount (a cost, an AFE amount, or a total) leaves the server except through `IJobCostsAppService` and the three cost reports. `WellEventDto` and `WellEventDetailDto` carry the AFE number and expense class and never an amount.
- Amounts are `decimal(12,2)`: not zero, between −9,999,999.99 and 9,999,999.99, at most two decimals (more is refused, not rounded). An AFE amount is more than zero and needs a number.
- AFE numbers are compared trimmed and without regard to case.
- Totals are sums of lines, worked out on read. Nothing calculated is stored.
- Error codes `WellStrap:JobCosts:<Rule>` with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests`.
- An upgrade changes no role and no existing event.
- Tests first; a test is watched failing before its code is written. A test of what a later request sees reads in a fresh unit of work.

## Review Focus

1. Someone without Job costs: every event method, list, report list, workbook and the Events tab. No amount, no total, and no cost report in the list. Sending the cost routes by hand is refused.
2. Removing what costs hang on: a log day, an event, a well, by someone with and without Edit job costs. Nothing is orphaned and nothing is removed silently.
3. A shared AFE: the same number typed with different case or spaces, with different amounts, on wells the user cannot see. The total counts only what the user can see and the budget is not added up.
4. Arithmetic: credits, a line of 0.01, three decimals sent by hand, the largest amount, many lines. Every total on a DTO equals the sum of the lines on the same DTO.
5. Ids sent by hand: a cost id of another event, a day id of another event as the copy source or target, an expense item of another tenant, an inactive item on a new line.

---

### Task 1: The permission, the two lists and their service

**Files:**
- Create: `src/...Domain/JobCosts/ExpenseItem.cs`, `ServiceCompany.cs`; `src/...Application.Contracts/JobCosts/JobCostListDtos.cs`; `src/...Application/JobCosts/JobCostListsAppService.cs`
- Modify: permissions (constants, definitions, `en.json`), `StarterRoles` and its test, `DefaultListsDataSeedContributor` (starter expense items, once: setting `WellStrap.ExpenseItemsOffered`), DbContext, error codes, `EveryServiceMethodTests` (open: needs Setup to change; names for pickers), `ApiRoutesTests`
- Create: migration `AddJobCostLists`
- Test: `test/...Tenancy.Tests/JobCosts/JobCostListsTests.cs`

**Interfaces — Produces:**
```csharp
public class ExpenseItem : AuditedAggregateRoot<Guid>, IMultiTenant { string Name (80, unique per tenant, case-insensitive); string? Code (20); bool IsActive; int SortOrder; }
public class ServiceCompany : AuditedAggregateRoot<Guid>, IMultiTenant { string Name (80, unique); string? ShortName (30); string? VendorNumber (30); string? Phone (30); bool IsActive; }
public interface IJobCostListsAppService {   // routes under /api/app/job-cost-lists
    Task<ListResultDto<ExpenseItemDto>> GetExpenseItemsAsync(bool includeInactive = false);
    Task<ExpenseItemDto> CreateExpenseItemAsync(SaveExpenseItemDto input);      // Setup
    Task<ExpenseItemDto> UpdateExpenseItemAsync(Guid id, SaveExpenseItemDto input);
    Task DeleteExpenseItemAsync(Guid id);                                         // refused when used on a cost line (Task 2 wires the check)
    Task<ListResultDto<ServiceCompanyDto>> GetServiceCompaniesAsync(bool includeInactive = false);
    Task<ServiceCompanyDto> CreateServiceCompanyAsync(SaveServiceCompanyDto input);
    Task<ServiceCompanyDto> UpdateServiceCompanyAsync(Guid id, SaveServiceCompanyDto input);
    Task DeleteServiceCompanyAsync(Guid id);
}
```
Codes: `DuplicateName`, `InUse`. Reading the lists needs Wells; changing them needs Setup. Starter expense items (about twenty, each with a code): rig time, downhole pump, rods, tubing, tubing anchor or packer, wellhead and surface equipment, pumping unit repair, electrical, flowline and fittings, chemicals, hot oil, trucking, water hauling, roustabout labour, supervision, wireline, cementing, rental tools, fishing tools, other.

- [ ] Tests: a new tenant has the starter expense items in order and no service companies; offered once (a deleted one is not put back by a second seed); names unique without regard to case, per tenant; lengths; create, update, delete, inactive hidden unless asked; changing needs Setup, reading needs Wells; `StarterRolesTests`: Engineer has both new permissions, Production clerk has Job costs, Pumper and Read only neither; the tenant administrator has both. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Job costs: the permission, expense items and service companies".

### Task 2: Cost lines, the AFE on the event, and their rules

**Files:**
- Create: `src/...Domain.Shared/Wells/ExpenseClass.cs`; `src/...Domain/JobCosts/EventCost.cs`, `JobCostManager.cs`
- Modify: `WellEvent` (ExpenseClass, AfeNumber, AfeAmount; `IsFieldOnly` false when any is set), `WellEventValues` (ExpenseClass), `WellEventManager` (`RemoveDayAsync` and `DeleteAsync` take `bool mayRemoveCosts`), `WellDetailCleaner` (costs go with the well), `JobCostListsAppService` (in-use checks), DbContext, error codes, `en.json`
- Create: migration `AddEventCosts`
- Test: `test/...Tenancy.Tests/JobCosts/JobCostManagerTests.cs`

**Interfaces — Produces:**
```csharp
public enum ExpenseClass { LeaseOperating = 1, Workover = 2, Capital = 3 }
public record CostValues(Guid ExpenseItemId, decimal Amount, Guid? ServiceCompanyId = null, string? Comment = null);
public class EventCost : AuditedAggregateRoot<Guid>, IMultiTenant { Guid WellId; Guid WellEventId; Guid WellEventDayId; Guid ExpenseItemId; decimal Amount; Guid? ServiceCompanyId; string? Comment; }
public class JobCostManager : DomainService {
    Task<EventCost> AddAsync(WellEvent e, Guid dayId, CostValues values);
    Task UpdateAsync(EventCost cost, CostValues values);
    Task DeleteAsync(EventCost cost);
    Task<int> CopyDayAsync(WellEvent e, Guid fromDayId, Guid toDayId);   // answers how many lines; refused when the target has lines or the source has none
    Task SetAfeAsync(WellEvent e, string? number, decimal? amount);
    Task<List<EventCost>> OfEventAsync(Guid eventId);
    Task<int> CountOfDayAsync(Guid dayId);
    Task<HashSet<Guid>> EventsWithCostsAsync(IReadOnlyCollection<Guid> eventIds);
}
// WellEventManager:
Task RemoveDayAsync(WellEvent e, Guid dayId, bool mayRemoveCosts);
Task DeleteAsync(WellEvent e, bool mayRemoveCosts);
```
Codes: `AmountZero`, `AmountOutOfRange`, `AmountTooFine`, `UnknownReference` (Field), `InactiveReference` (Field), `DayNotOfEvent`, `AfeAmountNeedsNumber`, `AfeAmountNotPositive`, `CopyTargetHasCosts`, `CopySourceEmpty`, `DayHasCosts` (Count), `EventHasCosts` (Count), `InUse`.

- [ ] Tests: each code; a credit is kept; the comment is trimmed; an inactive item or company is refused on a new line and kept on an old one; a day id of another event is refused for add and for both ends of a copy; copy adds equal lines with new ids; AFE set, changed, cleared (clearing the number clears the amount); `IsFieldOnly` false with a class or an AFE; removing a day or an event with costs is refused without `mayRemoveCosts` and removes the lines with it; deleting a well removes its costs; an expense item or company on a line cannot be deleted. Reads that check removal are made in a fresh unit of work. Run, see fail.
- [ ] Implement. Stage 9's callers pass `mayRemoveCosts` from the caller's permissions (Task 3); until then the app service passes `false`. Run, pass; stage 9's event tests still pass.
- [ ] Commit: "Job costs: cost lines, the AFE and their rules".

### Task 3: Totals and the job costs service

**Files:**
- Create: `src/...Domain/JobCosts/JobCostTotals.cs`; `src/...Application.Contracts/JobCosts/JobCostDtos.cs`; `src/...Application/JobCosts/JobCostsAppService.cs`
- Modify: `WellEventDtos` (ExpenseClass and AfeNumber on detail; ExpenseClass on save), `WellEventsAppService` (passes `mayRemoveCosts`; `IsFieldOnly` also false when the event has cost lines), `EveryServiceMethodTests`, `ApiRoutesTests`
- Test: `test/...Domain.Tests/JobCosts/JobCostTotalsTests.cs`; `test/...Tenancy.Tests/JobCosts/JobCostsAppServiceTests.cs`, `JobCostsAccessTests.cs`

**Interfaces — Produces:**
```csharp
public static class JobCostTotals {
    public static decimal Sum(IEnumerable<decimal> amounts);
    public static (decimal? Remaining, decimal? PercentSpent) Against(decimal spent, decimal? afeAmount);   // percent to one decimal
    public static string? AfeKey(string? number);                                                           // trimmed, upper-case; null for empty
    public static decimal? SharedBudget(IEnumerable<decimal?> afeAmounts);                                  // the largest, or null
}
public interface IJobCostsAppService {   // routes under /api/app/job-costs; every id is the event's unless said
    Task<EventCostsDto> GetAsync(Guid id);
    Task<ListResultDto<EventCostTotalDto>> GetForWellAsync(Guid id);          // the well's id: each event's total, for the Events tab
    Task<EventCostsDto> AddAsync(Guid id, Guid dayId, SaveCostDto input);
    Task<EventCostsDto> UpdateAsync(Guid id, Guid costId, SaveCostDto input);
    Task<EventCostsDto> DeleteAsync(Guid id, Guid costId);
    Task<EventCostsDto> CopyDayAsync(Guid id, Guid dayId, Guid fromDayId);
    Task<EventCostsDto> SetAfeAsync(Guid id, SetAfeDto input);
}
```
`EventCostsDto`: AfeNumber, AfeAmount, Spent, Remaining, PercentSpent, Days[{DayId, WorkDate, Hours, Total, Lines[{Id, ExpenseItemId, ExpenseItemName, ExpenseItemCode, Amount, ServiceCompanyId, ServiceCompanyName, Comment}]}] in date order, ByExpenseItem[{Name, Code, Amount}] largest first, and `SharedAfe` (null unless another visible event carries the number): {EventCount, Spent, Budget}.

- [ ] `JobCostTotalsTests`: credits; 0.01; no AFE → null remaining; over → negative remaining and more than 100 percent; `AfeKey(" w-2611 ")` = `AfeKey("W-2611")`; shared budget is the largest. Run, see fail; implement; pass.
- [ ] `JobCostsAppServiceTests`: the mockup's event gives the mockup's figures (12,395.00; 1,225.00; 13,620.00; remaining 14,380.00; 48.6; by item) and every total equals the sum of the lines beside it; a shared AFE across three events with different amounts and case; `GetForWellAsync`; copy; the event's `IsFieldOnly` and its delete rule once it has a cost. `JobCostsAccessTests`: each row of the design's section 8 both ways; without Job costs every method here refuses and the event methods carry no amount (the DTO types have no amount property: asserted by reflection); a limited user gets not-found outside their access and a shared AFE that counts only their events; a day or event with costs is deleted through the event service only with Edit job costs. Routes pinned; the every-method guard walks all seven. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Job costs service and totals".

### Task 4: Setup pages for the two lists

**Files:**
- Create: `react/src/features/setup/{ExpenseItemsPage.tsx, ServiceCompaniesPage.tsx, jobCostLists.ts}` with tests
- Modify: `SetupLayout.tsx`, router, `react/src/test/render.tsx`

- [ ] Tests: each page lists its entries with the mockup's columns, inactive ones greyed; add, edit and delete through a dialog send the right bodies to the right routes; a refusal (duplicate name, in use) shows the server's sentence; both appear in Setup's navigation. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Setup: expense items and service companies".

### Task 5: Costs on the event page

**Files:**
- Create: `react/src/features/wells/events/costs/{api.ts, CostsCard.tsx, CostDialog.tsx, AfeDialog.tsx, format.ts, testData.ts}` with tests
- Modify: `EventPage.tsx` (the card; delete confirmations say how many cost lines go), `EventDialog.tsx` (expense class), `EventsTab.tsx` (a Cost column for holders), `events/api.ts`

- [ ] Tests: the card is not rendered, and its request not made, without Job costs; with it, the mockup's figures, days and by-item table, a credit in parentheses, the shared-AFE line, and no buttons; with Edit job costs: Add a cost per day, Edit and Delete per line, Copy from on a day with none (offering the days that have lines), Edit AFE and Remove AFE, each sending its body to its route; an over-budget event shows Over and a red bar; money formatting (`$13,620.00`, `(1,200.00)`); the Events tab shows a Cost column only to holders; the event dialog sends the expense class. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Costs and AFE on the event page".

### Task 6: Reports

**Files:**
- Create: `src/...Application/Reports/JobCosts/JobCostReports.cs`
- Modify: `ReportGroup` (`JobCosts = 6`), `ReportsPage.tsx` (group order: after Wells), `EveryReportTests` (thirty-five), `ReportTestBase.SeedEverythingAsync` (a cost on an event of each route)
- Test: `test/...Tenancy.Tests/Reports/JobCosts/JobCostReportsTests.cs`; `ReportsPage.test.tsx`

| Key | Dates | Group | Columns |
|---|---|---|---|
| `job-cost-summary` | Range, by the event's date | Lease | date, well, summary, class, AFE, AFE amount, spent (total), remaining, days worked |
| `costs-by-expense-item` | Range, by work date; option `none`, `lease`, `class` | none, Lease or Class | expense item, code, lines, amount (total) |
| `daily-job-costs` | Range, by work date | Lease | date, well, event, day's cost (total), running total |

All three: `DataPermission = WellStrap.JobCosts`. `costs-by-expense-item` with no grouping is an aggregate over wells, so it is listed in `EveryReportTests.Aggregates` with a test of its own that holds its amounts to the user's access.

- [ ] Tests: the mockup's summary figures and subtotals, AFE amount not totalled; an event listed when it has costs or an AFE and its date is in range; by-item sums equal the lines in range under each option; daily running totals; all three absent from the list and refused without Job costs; a limited user's amounts are theirs; the count test says thirty-five; the guard passes. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Reports: job costs".

### Task 7: Demo data

**Files:**
- Create: `src/...Domain/DemoData/DemoCostPlan.cs`, `DemoCostPlanBuilder.cs`, `DemoCostLoader.cs`
- Modify: `IDemoDataAppService` (`CanAddCosts`, `AddCostsAsync`), `DemoDataAppService`, demo-data page, `ApiRoutesTests`
- Test: `test/...Domain.Tests/DemoData/DemoCostPlanBuilderTests.cs`; `test/...Tenancy.Tests/DemoData/DemoCostsTests.cs`

- [ ] Tests: the plan is the same for the same events; every demo rig job (an event with a log of two or more days) gets three to six lines a day from the starter items, some with a service company; about a dozen AFEs, exactly two over, two events sharing one; three demo service companies are added when absent; loaded through the manager, so no rule is broken; a tenant loaded before this stage gets them from Add costs once. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Demo job costs".

### Task 8: Guide and wrap-up

- [ ] Guide step 20: upgrade (three tables, three columns, two permissions, one list offered once); tick Job costs on the roles that should see money; add costs to a demo job and check the totals against the lines; set an AFE and run it over; the shared AFE line; sign in as a pumper and see no costs anywhere; the three reports; the two Setup pages.
- [ ] `docs/mockups/stage-10/README.md` "what was built differently"; spec "As built"; parent design: stage table row, open items.
- [ ] Full `dotnet test` (background, nothing else running, poll), `npm test`, type check, build. Look at the event page with its costs card, one Setup page and the Job cost summary.
- [ ] Final review against the Review Focus list; Critical and Important findings fixed test-first; the rest ledgered.
