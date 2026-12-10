# Stage 9: Well Events and Downtime Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A well has events; a pumper marks a well down and back on; allocation reduces a well's share of a day by the part of the day it was down.

**Architecture:** `WellEvent` is an aggregate on a well with a child daily log. A pure `Downtime` helper turns a well's events into hours down per day (overlaps merged, an open one running on). `AllocationRules.Share` takes each participant's share of the day up; `AllocationCalculator` supplies it and stores hours down on each well-day. A `WellEventManager` keeps the event's rules and tells the calculator which days to redo. One application service serves the well's Events tab, the event page and the tenant Events page. Two reports join the stage 8 engine.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQLite in tests), React 19 + TanStack Router/Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-9-well-events-design.md`

## Global Constraints

- The old system is "research data" everywhere. Nothing from it enters the repository.
- Commits under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- No new permission. Mark down, mark back on, and changing an event's down time, back-on time, reason and comments: `WellStrap.Wells.FieldEntry` or `WellStrap.Wells.Edit`. Everything else on an event and its log: `WellStrap.Wells.Edit`. Delete: `WellStrap.Wells.Delete`, or FieldEntry when the event holds only what field entry can set. See: `WellStrap.Wells`.
- Times are `DateTime` with `DateTimeKind.Unspecified`, wall-clock as typed, compared with `Clock.Now`. No time zone anywhere.
- Allocation rule (spec section 7): `rate for the day = test rate × (24 − hours down) ÷ 24`; a full-day test today means up all day; if downtime leaves nobody with a rate above zero but there would have been without it, share as if there were no downtime; non-producing statuses exactly as stage 4; wells add up to the battery.
- A downtime change redoes open days only (`DaysChangedAsync(battery, from, to)` with `includeClosed: false`). Closed days are never changed by an event.
- An upgrade changes no stored allocation: with no events, every stored row is what a rebuild gives (`MatchesRebuildAsync`), and `HoursDown` is 0.
- Error codes `WellStrap:WellEvents:<Rule>` with sentences in `en.json`.
- Service methods go through `Scope` and `EveryServiceMethodTests`; routes pinned in `ApiRoutesTests`; reports pass `EveryReportTests`.
- Tests first; a test is watched failing before its code is written.

## Review Focus

1. Days at the edges of an interval: down at 23:59, back on at 00:00, an interval inside one day, one spanning a month end and a closed period's last day. Hours down are right for each day and only open days are redone.
2. A well that changed battery, or went to a non-producing status, while down: each battery is redone for its own days; the status rule still wins.
3. Changing or deleting an event's times: the days that are no longer covered are redone as well as the newly covered ones.
4. A field-entry holder sending the full update by hand (log lines, failure fields, another well's event id, an event on a well outside their access): refused, nothing saved.
5. A well left down for a long time, and a tenant with thousands of events: the redo after a change is bounded to the days touched and through the battery's last gauged day; the Events page and the well header do not load every event.

---

### Task 1: Downtime arithmetic and the allocation rule

**Files:**
- Create: `src/...Domain/Wells/Events/Downtime.cs`
- Modify: `src/...Domain/Production/AllocationRules.cs`
- Test: `test/...Domain.Tests/Wells/DowntimeTests.cs`, `test/...Domain.Tests/Production/AllocationRulesTests.cs` (add)

**Interfaces — Produces:**
```csharp
public readonly record struct DownInterval(DateTime From, DateTime? To);
public static class Downtime {
    /// Hours of the day covered, overlaps merged, an open interval running to the day's end. 0..24, exact.
    public static decimal HoursDown(IEnumerable<DownInterval> intervals, DateOnly day);
    /// Hours covered inside [from, to), an open interval ending at `now` if that is earlier than `to`.
    public static decimal HoursDown(IEnumerable<DownInterval> intervals, DateTime from, DateTime to, DateTime now);
    /// First and last day any interval touches; an open one ends at `through`.
    public static (DateOnly From, DateOnly To)? DaysTouched(IEnumerable<DownInterval> intervals, DateOnly through);
}
// Participant gains a last parameter:
public record Participant(Guid CompletionId, string Name, bool IsProducing, bool WasJustShutIn, decimal? BasisRate,
    bool BasisIsFullDayTestToday, decimal HoursDown = 0);
```

- [ ] `DowntimeTests`: one interval inside a day (06:10–11:40 → 5.5); spanning midnight (each day its part); whole day (24); two overlapping intervals merged; two apart added; open interval → to the day's end; back on at 00:00 of the day → 0 for that day; interval before or after the day → 0; `DaysTouched` for closed, open and none. Run, see fail.
- [ ] Implement `Downtime`. Run, pass.
- [ ] `AllocationRulesTests` (add): the mockup's day (rates 12, 8, 16, 3.5; third well 5.5 h down; figure 32.02 → 10.72, 7.15, 11.02, 3.13); a well down 24 h takes nothing and the others take all; a well with a full-day test today ignores its hours down; every producing well down 24 h → shared as if no downtime; one producing well down 12 h still gets everything; a non-producing well with hours down behaves as in stage 4; volumes sum to the figure in each. Existing tests unchanged and passing. Run, see the new ones fail.
- [ ] Implement in `Share`: `Effective(x)` multiplies `BasisRate` by `(24 − HoursDown) / 24` unless `BasisIsFullDayTestToday`; if the counting wells' effective rates are all zero and their plain rates are not, use plain rates. Run, pass.
- [ ] Commit: "Downtime hours and the allocation rule that uses them".

### Task 2: The well event, its rules and its storage

**Files:**
- Create: `src/...Domain.Shared/Wells/WellEventCategory.cs`; `src/...Domain/Wells/Events/WellEvent.cs`, `WellEventManager.cs`
- Modify: `ListKind` (`EventReason = 12`, `EventStatus = 13`), `UsageCheckers`, `DefaultListsDataSeedContributor`, `WellStrapSettings` (`EventListsOffered`), DbContext + mapping, error codes, `en.json`, well deletion (events go with the well)
- Create: migration `Added_WellEvents`
- Test: `test/...Tenancy.Tests/Wells/Events/WellEventManagerTests.cs`, `EventListsTests.cs`

**Interfaces — Produces:**
```csharp
public enum WellEventCategory { Subsurface = 1, Surface = 2, Other = 3 }
public record WellEventValues(WellEventCategory Category, string Summary, Guid? ReasonId = null, Guid? StatusId = null,
    DateTime? DownFrom = null, DateTime? BackOn = null, DateOnly? WorkStarted = null, DateOnly? WorkEnded = null,
    string? Contractor = null, string? WhatFailed = null, string? FailureCause = null, decimal? FailureDepth = null, string? Comments = null);
public record FieldEventValues(DateTime? DownFrom, DateTime? BackOn, Guid? ReasonId, string? Comments);
public class WellEvent : AuditedAggregateRoot<Guid>, IMultiTenant {  // WellId, the fields above, Days
    public DateOnly Date { get; }            // down time's day, else WorkStarted, else creation day
    public bool IsDown { get; }              // DownFrom set and BackOn null
    public bool IsFieldOnly { get; }         // nothing set beyond FieldEventValues, category and summary; no Days
}
public class WellEventDay : Entity<Guid> { DateOnly WorkDate; decimal? Hours; string? Narrative; }
public class WellEventManager : DomainService {
    Task<WellEvent> CreateAsync(Well well, WellEventValues values);
    Task UpdateAsync(WellEvent e, WellEventValues values);
    Task UpdateFieldAsync(WellEvent e, FieldEventValues values);
    Task<WellEvent> MarkDownAsync(Well well, DateTime downFrom, Guid? reasonId, string? comments); // summary = reason's name, else "Down"; category Other
    Task MarkBackOnAsync(WellEvent e, DateTime backOn, string? comments);                          // comments appended on a new line
    Task DeleteAsync(WellEvent e);
    Task<WellEventDay> SetDayAsync(WellEvent e, Guid? dayId, DateOnly workDate, decimal? hours, string? narrative);
    Task RemoveDayAsync(WellEvent e, Guid dayId);
    Task<List<DownInterval>> IntervalsAsync(Guid wellId, DateOnly from, DateOnly to);  // those touching the days
    Task<WellEvent?> OpenDowntimeAsync(Guid wellId);
}
```
Codes: `BackOnNeedsDown`, `BackOnBeforeDown`, `TimeInFuture`, `AlreadyDown` (data: Summary, Since), `NotDown`, `WorkEndBeforeStart`, `DayTaken`, `FailureDepthTooDeep`, `HoursOutOfRange` (0–24), `SummaryRequired`. Lengths: summary 120, contractor 80, what failed 120, cause 120, comments 2000, narrative 2000.

- [ ] `WellEventManagerTests`: each code above; a quick mark's summary and category; one open downtime per well (a second mark is refused, a closed overlapping event is allowed); `IsFieldOnly`; `Date`; deleting a well removes its events; inactive reason refused, as other list items are. `EventListsTests`: a new tenant has the starter reasons and statuses (spec section 9); an existing tenant gets them once and not again after one is deleted; both lists appear in Setup's list kinds and an in-use reason cannot be deleted. Run, see fail.
- [ ] Implement entity, manager, mapping, migration, lists. The manager does not touch allocation yet (Task 3). Run, pass.
- [ ] Commit: "Well events: the record, its rules and its lists".

### Task 3: Downtime reaches allocation

**Files:**
- Modify: `Allocations.cs` (`WellDailyAllocation.HoursDown`, `WellDay`), `AllocationCalculator.cs`, `WellEventManager.cs`, production DTOs and `ProductionAppService` (hours down per well-day)
- Create: migration `Added_HoursDown`
- Test: `test/...Tenancy.Tests/Production/DowntimeAllocationTests.cs`; `ApiRoutesTests` unaffected

**Interfaces — Produces:** `WellDailyAllocation.HoursDown` (decimal, 0–24, two decimals stored); `AllocationCalculator.WellDowntimeChangedAsync(Guid wellId, DateOnly from, DateOnly to)` redoing open days for every battery a completion of the well was assigned to on those days, `to` capped at each battery's last day with a production figure; production well-day DTOs gain `HoursDown`.

- [ ] `DowntimeAllocationTests`, through the manager and the stored rows:
  - marking a well down mid-day reduces its stored share that day and raises the others'; the battery still adds up; `HoursDown` stored;
  - marking back on the next morning: both days right;
  - changing the back-on time earlier redoes the days no longer covered; deleting the event restores the original rows exactly;
  - an open downtime: days gauged afterwards give the well nothing;
  - a day in a closed period is left as stored, and `DaysChangedAsync(..., includeClosed: true)` then brings it in line;
  - a well that moves battery while down: each battery reduced for its own days;
  - a well down whose status is shut in: stage 4's result;
  - with no events every battery `MatchesRebuildAsync` and every `HoursDown` is 0 (the upgrade changes nothing);
  Run, see fail.
- [ ] Implement: calculator loads the wells' intervals once for the whole range being synced (not per day), passes `HoursDown` to `Participant`, stores it; manager calls `WellDowntimeChangedAsync` with the union of the days the old and new times touch. Run, pass. Run the whole Production and Gauging test folders: pass.
- [ ] Commit: "Allocation takes a well's downtime into account".

### Task 4: The application service

**Files:**
- Create: `src/...Application.Contracts/Wells/Events/WellEventDtos.cs`, `IWellEventsAppService.cs`; `src/...Application/Wells/Events/WellEventsAppService.cs`
- Modify: well overview DTO (`DownSince`, `DownEventId`, `DownSummary`), `EveryServiceMethodTests` tables, `ApiRoutesTests`
- Test: `test/...Tenancy.Tests/Wells/Events/WellEventsAppServiceTests.cs`, `WellEventsAccessTests.cs`

**Interfaces — Produces** (routes under `/api/app/well-events`):
```csharp
Task<WellEventListDto> GetListAsync(WellEventListInput input);   // View: DownNow | Open | All; Category?, ReasonId, LeaseId, RouteId, From, To; SkipCount, MaxResultCount (≤ 200); answers Items, TotalCount, DownNowCount, OpenCount
Task<List<WellEventDto>> GetForWellAsync(Guid wellId);           // GET /for-well/{wellId}
Task<WellEventDetailDto> GetAsync(Guid id);                      // with Days and ClosedDaysLeft (days its downtime touches in a closed period)
Task<WellEventDetailDto> CreateAsync(Guid wellId, SaveWellEventDto input);
Task<WellEventDetailDto> UpdateAsync(Guid id, SaveWellEventDto input);
Task<WellEventDetailDto> UpdateFieldAsync(Guid id, SaveFieldEventDto input);   // PUT /{id}/field
Task<WellEventDetailDto> MarkDownAsync(Guid wellId, MarkDownDto input);       // POST /mark-down/{wellId}
Task<WellEventDetailDto> MarkBackOnAsync(Guid id, MarkBackOnDto input);       // POST /{id}/mark-back-on
Task DeleteAsync(Guid id);
Task<WellEventDetailDto> AddDayAsync(Guid id, SaveWellEventDayDto input);
Task<WellEventDetailDto> UpdateDayAsync(Guid id, Guid dayId, SaveWellEventDayDto input);
Task<WellEventDetailDto> DeleteDayAsync(Guid id, Guid dayId);
Task<WellEventChoicesDto> GetChoicesAsync();                     // active reasons and statuses, the user's leases and routes
```
`WellEventDto`: Id, WellId, WellName, Date, Summary, Category, ReasonName, StatusName, DownFrom, BackOn, IsDown, IsOpen, HoursDown (to now when open), RouteName, IsFieldOnly. An event is **open** when it is down, or has a work start and no work end. Statuses are a tenant's own words and carry no "complete" flag, so the Open view does not read them; the mockup's caption said "status is not complete" and the as-built note corrects it.

- [ ] `WellEventsAppServiceTests`: each method's happy path; list views and counts; `DownNow` ordered longest first; `ClosedDaysLeft`; paging cap. `WellEventsAccessTests`: section 8's table, each row both ways (`Permissions.Deny`); field entry sending `UpdateAsync`, a day, or a delete of a non-field-only event is refused and nothing changes; a limited user gets not-found for an event or well outside their access, and their list and counts hold only their wells. Routes pinned. `EveryServiceMethodTests` passes with every method decided as scoped. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Well events service".

### Task 5: Events on the well page

**Files:**
- Create: `react/src/features/wells/events/{api.ts, EventsTab.tsx, MarkDownDialog.tsx, BackOnDialog.tsx, EventDialog.tsx, format.ts, testData.ts}` with tests
- Modify: `WellLayout.tsx` (Events tab; the "Down since" line on every tab), routes, `react/src/test/render.tsx`

- [ ] Tests: the tab lists events newest first with the mockup's columns; **Mark down** when up and **Back on** when down, for field entry or Edit; neither for a viewer; **Add an event** only with Edit; Mark down sends `{ downFrom, reasonId, comments }` and nothing else, opening with the time now; Back on sends `{ backOn, comments }`; a refused save shows the server's sentence; the header line shows on Overview too; hours formatted to one decimal. Run, see fail.
- [ ] Implement. Date and time are two inputs (`type="date"`, `type="time"`) joined to `yyyy-MM-ddTHH:mm` with no zone. Run, pass.
- [ ] Commit: "Events tab, mark down and back on".

### Task 6: The event page and its daily log

**Files:**
- Create: `react/src/features/wells/events/{EventPage.tsx, DayDialog.tsx}` with tests; route `/wells/$wellId/events/$eventId`
- Modify: `EventDialog.tsx` (full edit and field-only edit modes)

- [ ] Tests: the page shows every field and the log in date order; with Edit: Edit, Delete, Add a day, and Edit/Delete per line; with field entry only: an Edit that offers the down time, back-on time, reason and comments and sends only those to `/field`, Delete only when the event is field-only, and no log buttons; the closed-days notice shows when `closedDaysLeft` is not empty; deleting returns to the Events tab. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Event page and daily log".

### Task 7: The Events page, Setup lists, and hours down on Production

**Files:**
- Create: `react/src/features/events/{EventsPage.tsx, search.ts}` with tests; route `/events`; nav item after Production (needs Wells)
- Modify: Setup list kinds (labels "Event reasons", "Event statuses"); Production well-day tables (an hours-down column, empty when zero)

- [ ] Tests: opens on Down now with the count chips from the server; switching view, filters and paging go to the address and the request; All shows From and To; "Down for" reads as days and hours; rows link to the well's event page; Setup offers the two lists; Production shows hours down and nothing for zero. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Events page; hours down on Production".

### Task 8: Reports

**Files:**
- Create: `src/...Application/Reports/Wells/WellEventReports.cs`
- Modify: `WellProductionReports.cs` (Well allocations, daily: `hoursDown` column), `EveryReportTests` (thirty-two), `ReportTestBase.SeedEverythingAsync` (an event on a well of each route today)
- Test: `test/...Tenancy.Tests/Reports/Wells/WellEventReportsTests.cs`

| Key | Dates | Group | Columns |
|---|---|---|---|
| `downtime` | Range | Lease | well, events, hours down, percent of range down; hours totalled |
| `well-events` | Range | Lease | date, well, summary, category, reason, status, down from, back on, hours down, what failed |

- [ ] Tests: `downtime` counts only hours inside the range, an open event to the range's end or now, overlapping events once, and agrees with the sum of stored `HoursDown` for whole days in range; a well with no downtime is not listed; `well-events` lists by event date and by where the well was that day; both hidden without Wells; the count test says thirty-two; the guard passes. Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Reports: downtime and well events".

### Task 9: Demo data

**Files:**
- Modify: `DemoDataPlanBuilder` (events), a `DemoEventsLoader`, `IDemoDataAppService` (`CanAddEvents`, `AddEventsAsync`), demo-data page
- Test: `test/...Domain.Tests/DemoData/…` (plan), `test/...Tenancy.Tests/DemoData/DemoEventsTests.cs`

- [ ] Tests: the plan is the same for the same day; a few hundred events over two years; six wells down now; several part-day downtimes in the last thirty days; the case well # 5 has a rod part with a log and failure record; no event breaks a manager rule (loaded through the manager); after loading, every battery `MatchesRebuildAsync`; a tenant loaded before this stage gets events from Add events once, and its open days are redone; nothing from the research data (names are built from the builder's own word lists). Run, see fail.
- [ ] Implement. Run, pass.
- [ ] Commit: "Demo events".

### Task 10: Guide and wrap-up

- [ ] Guide step 19: upgrade (two tables, one column, two lists, no permission); mark a well down as `pumper.north` and see it on Events and in the header; back on the next morning; check that day's shares on Production against the rule; an event in a closed period leaves the day alone until redone; add a job with a log as the administrator; run both reports.
- [ ] `docs/mockups/stage-9/README.md` "what was built differently"; spec "As built"; parent design: stage table row, open items (costs and AFE as stage 10, run time, inspections, max days down).
- [ ] Full `dotnet test` (background, nothing else running, poll), `npm test`, type check, build. Look at the Events tab with a well down, the Events page and the event page.
- [ ] Final review against the Review Focus list; Critical and Important findings fixed test-first; the rest ledgered.
