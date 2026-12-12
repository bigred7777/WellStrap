# Stage 18: faster access checks Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task, inline. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A limited user's scope reads only rows that bear on what they are assigned, once per request, with every answer unchanged.

**Architecture:** `AccessScope.ReachAsync` is rewritten as queries the database filters ("in force today" as a NOT EXISTS, joined to what the user is assigned). The current user's selection and reach are kept in the current unit of work's `Items` and dropped by `WellStrapDbContext` when it saves a change to an entity the scope depends on. The old method lives on in the test project as the reference.

**Tech Stack:** ABP 11, EF Core (SQL Server; SQLite files in tests), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-12-wellstrap-stage-18-access-scope-design.md`

## Global Constraints

- `AccessScope`'s public methods keep their signatures and meaning. No call site changes.
- No schema change, no migration: `dotnet ef migrations has-pending-model-changes` reports none.
- Queries translate on SQL Server and SQLite; nothing is evaluated on the client that the old code did in the database.
- Nothing is remembered beyond one unit of work.
- "Today" is `TenantClock.Today`. No other clock read (the stage 17 scan test stays green).
- The old system is "research data" only; nothing from it enters the repository.
- Full `dotnet test` runs alone, with no file edits while it runs.

## Review Focus

1. A completion with a future-dated row that names an assigned route: not seen until that date.
2. A completion whose row in force today moved it off the user's route, with an older row still naming it: not seen.
3. A well with two completions, seen through completion A: the battery of completion B's row in force today is seen too.
4. A user limited with only leases or operators assigned: wells and fed batteries are right without any of the four assignment kinds.
5. A request that changes a user's assignments and then asks for the scope gets the new answer, not the kept one.

Each has a named case in Task 1's reference comparison or Task 3's tests.

---

### Task 1: The reference, the comparison and the row counter (tests only)

**Files:**
- Create: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Access/ReferenceReach.cs`, `Access/ScopeMatchesReferenceTests.cs`, `test/WellheadDynamics.WellStrap.TestBase/RowsRead.cs`
- Modify: `test/WellheadDynamics.WellStrap.Tenancy.Tests/WellStrapTenancyTestModule.cs` (register the interceptor)

**Interfaces:**
- Produces:
  - `ReferenceReach.ReachAsync(IServiceProvider, AccessSelection, DateOnly today) : Task<(HashSet<Guid> Wells, HashSet<Guid> Batteries)>` — today's `AccessScope.ReachAsync` body copied verbatim, reading through the same repositories.
  - `RowsRead.Count(Func<Task>) : Task<long>` — runs the action and returns the rows read by every command inside it; backed by a `DbCommandInterceptor` that adds `DataReaderDisposingEventData.ReadCount` to an `AsyncLocal` counter.

- [ ] **Step 1:** Write `ReferenceReach` and `RowsRead`; register the interceptor with `options.Configure(c => { c.UseSqlite(); c.DbContextOptions.AddInterceptors(...); })`.
- [ ] **Step 2:** Write `ScopeMatchesReferenceTests` (collection `SharedDemoLoad.Collection` for the demo cases):
  - `The_demo_tenant_gives_the_same_wells_and_batteries(seed)` — a theory over 12 seeds; each builds a selection from the demo tenant's own ids (1–3 kinds, 1–4 ids each, chosen by `new Random(seed)`) and asserts `Scope.VisibleWellIdsAsync(selection)` and `VisibleBatteryIdsAsync(selection)` set-equal the reference.
  - `Each_kind_alone_gives_the_same(AccessKind kind)`.
  - `Hand_built_cases_give_the_same` on a fresh tenant covering Review Focus 1–4 plus a well with no completion and a limited user with nothing assigned.
  - `Both_tiers_give_the_same(TenantTier tier)`.
  - `Rows_read_can_be_counted` — `RowsRead.Count` around a query of 3 known rows returns 3.
- [ ] **Step 3:** Run `t --filter "ScopeMatchesReference"`. Expected: PASS (the product still is the reference). This task is a safety net written before the change, not a RED step.
- [ ] **Step 4:** Commit `test: a reference for the access scope and a count of rows read`.

### Task 2: Ask the database only for what matches

**Files:**
- Modify: `src/WellheadDynamics.WellStrap.Domain/Access/AccessScope.cs` (`ReachAsync`, `VisibleLeaseIdsAsync`)
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Access/ScopeIsProportionalTests.cs`

**Interfaces:**
- Consumes: `RowsRead.Count`, `ReferenceReach`.
- Produces: `private IQueryable<CompletionAssignment> InForce(IQueryable<CompletionAssignment> history, DateOnly today)`; `ReachAsync` unchanged in signature and result.

- [ ] **Step 1: Write the failing test** `A_route_of_forty_wells_reads_about_forty_rows`: a tenant generated with bulk inserts (30,000 wells, one completion each, three history rows each: two superseded on other routes, one in force; 40 of them in force on route R; plus 40 wells whose superseded row names R). A selection of route R. Assert the wells equal the 40 expected, the batteries equal theirs, and `RowsRead.Count` around `VisibleWellIdsAsync(selection)` plus `VisibleBatteryIdsAsync(selection)` is `<= 400`. A second case: selection of one lease of 25 wells reads `<= 250`.
- [ ] **Step 2:** Run it. Expected: FAIL on the row count (about 240,000 read).
- [ ] **Step 3:** Rewrite `ReachAsync` per the design §5:
  - `InForce`: `history.Where(h => h.EffectiveDate <= today && !history.Any(l => l.CompletionId == h.CompletionId && l.EffectiveDate <= today && l.EffectiveDate > h.EffectiveDate))`.
  - lease wells by lease ids; assignment wells from `InForce` filtered by the four id lists and joined to completions, skipped when all four lists are empty.
  - fed batteries: `InForce` rows with a battery, joined to completions, whose well is a lease well (by lease ids) or among the assignment wells (as a subquery, not an id list).
  - `VisibleLeaseIdsAsync` takes the leases of seen wells from the same pieces.
- [ ] **Step 4:** Run `t --filter "ScopeIsProportional|ScopeMatchesReference|AccessScopeTests"`. Expected: PASS.
- [ ] **Step 5:** Commit `perf: the access scope asks the database only for what matches`.

### Task 3: Once per unit of work

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Access/ScopeMemo.cs`
- Modify: `AccessScope.cs` (`CurrentAsync`, the three `Visible…` methods when called without a selection), `src/WellheadDynamics.WellStrap.EntityFrameworkCore/EntityFrameworkCore/WellStrapDbContext.cs` (`SaveChangesAsync`)
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Access/ScopeOncePerRequestTests.cs`

**Interfaces:**
- Produces: `static class ScopeMemo { const string Key; static readonly Type[] DependsOn = { UserAccess, UserAccessAssignment, Well, Lease, Battery, Completion, CompletionAssignment }; static void Forget(IUnitOfWork? uow); }`. The kept value is keyed by user id, tenant id and today.

- [ ] **Step 1: Write the failing tests:**
  - `Asking_twice_in_one_unit_of_work_reads_once`: as a limited user inside one unit of work, `RowsRead.Count` of the second `VisibleWellIdsAsync()` is 0, and a call to `ReportsAppService` that asks twice reads the scope's rows once.
  - `A_saved_change_to_assignments_is_seen_by_the_next_ask` (Review Focus 5): ask, `LimitAsync` to another route with `autoSave`, ask again in the same unit of work: the new wells.
  - `A_saved_change_to_a_completions_history_is_seen_by_the_next_ask`.
  - `A_change_to_something_else_keeps_the_answer`: saving a fluid level reads 0 scope rows on the next ask.
  - `Another_user_in_the_same_unit_of_work_gets_their_own`.
  - `An_explicit_selection_is_never_kept`.
- [ ] **Step 2:** Run. Expected: FAIL on the first and fourth (rows read > 0).
- [ ] **Step 3:** Implement: keep `(AccessSelection, Wells, Batteries)` in `CurrentUnitOfWork.Items[ScopeMemo.Key]`; `WellStrapDbContext.SaveChangesAsync` calls `ScopeMemo.Forget(UnitOfWorkManager?.Current)` when `ChangeTracker.Entries()` has an added, modified or deleted entry of a `DependsOn` type, before calling base.
- [ ] **Step 4:** Run `t --filter "FullyQualifiedName~Tenancy.Access"`. Expected: PASS.
- [ ] **Step 5:** Commit `perf: the access scope is worked out once per unit of work`.

### Task 4: Measure, write up, verify

**Files:**
- Modify: the stage 18 design ("11. As built"), `docs/superpowers/specs/2026-12-07-wellstrap-design.md` (stage table row 18; the open item on the tenant-wide read)
- Test: `ScopeIsProportionalTests.A_user_who_sees_most_of_the_tenant` (records, with a loose bound, the rows read by `WellsAppService.GetListAsync` page 1 and one report for a user assigned an operator holding 25,000 of the wells)

- [ ] **Step 1:** Write the measuring test; record its figures in "As built".
- [ ] **Step 2:** Run the whole suite alone: `dotnet test`; then `dotnet ef migrations has-pending-model-changes`. Expected: all pass; no pending changes.
- [ ] **Step 3:** Self-review the branch diff against the design; fix Critical/Important with a failing test first; ledger minors.
- [ ] **Step 4:** Commit `docs: stage 18 as built`.
