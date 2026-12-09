# WellStrap Stage 5: Access Restrictions Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** An administrator can limit a user to part of a tenant's wells and batteries, and the limit holds on every read, write, list and total.

**Architecture:** Two tenant-scoped tables hold a user's switch and assignments. A domain service, `AccessScope`, answers for the current user what they can see; every application service that opens a well or battery asks it, and a refusal is "not found". Domain calculations never ask. A test lists every application service method and fails for any that has not been classified as scoped or deliberately open.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQL Server; SQLite in tests), React 19, TypeScript, TanStack Query/Router, Tailwind v4, Vitest, msw.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-5-access-design.md`

## Global Constraints

- The old system is called "research data" everywhere; nothing from it enters the repository.
- No user is limited until switched: an upgrade changes nothing for existing users.
- No current user (data seeding, demo load internals, calculations) means unlimited.
- Outside the scope answers `EntityNotFoundException` (HTTP 404), the same as an id that does not exist.
- Error codes are `WellStrap:Access:<Rule>` with sentences in `Domain.Shared/Localization/WellStrap/en.json`.
- Only a parameter named `id` goes in a route; every new route is pinned in `ApiRoutesTests`.
- No new permission. Managing access needs `IdentityPermissions.Users.Update`.
- Domain services (`GaugingCalculator`, `AllocationCalculator`, `InjectionCalculator`, triggers) are not scoped.
- Tests: transactions are off; use the helpers in `WellsTestBase` / `GaugingTestBase` / `ProductionTestBase`. Do not run `npm run build` while `dotnet test` runs.

## Review Focus

1. Reaching something outside the scope through a child id: a completion, wellbore, string, tank, meter, test or reading id passed with a well or battery id the user can see, or on a route that takes only the child id.
2. Counts and totals that include what the user cannot see: lease well counts, the wells total, gauging and test battery lists, Production's "All batteries".
3. "In force today": a well with two completions on different routes; an assignment dated tomorrow does not count yet; one dated today does.
4. No current user, and an unlimited user, see exactly what they saw before this stage.
5. A limited user posting a sheet with a foreign id slipped in: the injection sheet with a well outside their access, a test sheet for a battery outside it.

---

### Task 1: Records and the rule

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Access/AccessKind.cs`, `src/WellheadDynamics.WellStrap.Domain/Access/{UserAccess.cs, UserAccessAssignment.cs, AccessScope.cs}`
- Modify: `WellStrapDbContext` (tables `WsUserAccess` unique `UserId`; `WsUserAccessAssignments` unique `UserId+Kind+TargetId`), migration `AddUserAccess`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Access/{AccessTestBase.cs, AccessScopeTests.cs}`

**Interfaces — Produces:**
- `enum AccessKind { Operator = 1, Lease = 2, Route = 3, Battery = 4, Foreman = 5, Superintendent = 6 }`
- `UserAccess(Guid id, Guid userId, Guid? tenantId)` with `bool IsLimited { get; set; }`; `UserAccessAssignment(Guid id, Guid userId, AccessKind kind, Guid targetId, Guid? tenantId)`
- `record AccessSelection(bool IsLimited, IReadOnlyDictionary<AccessKind, IReadOnlyCollection<Guid>> Assigned)` with `static AccessSelection Unlimited`
- `AccessScope : DomainService`:
  - `Task<AccessSelection> CurrentAsync()` (unlimited when there is no current user or no row)
  - `Task<AccessSelection> OfUserAsync(Guid userId)`
  - `Task<HashSet<Guid>?> VisibleWellIdsAsync(AccessSelection? selection = null)` — `null` means all
  - `Task<HashSet<Guid>?> VisibleBatteryIdsAsync(AccessSelection? selection = null)` — `null` means all
  - `Task<Well> WellAsync(Guid id)`, `Task<Battery> BatteryAsync(Guid id)` — throw `EntityNotFoundException` when missing or outside
  - `Task<bool> CanSeeWellAsync(Guid id)`, `Task<bool> CanSeeBatteryAsync(Guid id)`
  - `Task<bool> WouldSeeAsync(Well well, IEnumerable<Completion> completions)` — the rule on in-memory values
- `AccessTestBase : ProductionTestBase` with `Task<Guid> NewUserAsync(string name)`, `Task LimitAsync(Guid userId, params (AccessKind kind, Guid id)[] assigned)`, `Task<T> AsUserAsync<T>(Guid userId, Func<Task<T>> call)` (changes the current principal for the call)

- [ ] **Step 1:** Write `AccessScopeTests` (one tenant, `SeedBasicsAsync`, wells on two batteries/routes/foremen/leases):
  - `No_current_user_and_an_unlimited_user_see_everything` — both ids sets are `null`
  - `Limited_with_nothing_assigned_sees_nothing` — both sets empty; `WellAsync` throws `EntityNotFoundException`
  - `Each_kind_reaches_its_wells` (theory over the six kinds) — exact well id sets
  - `A_well_is_in_when_any_completion_matches_today` — two completions on different routes
  - `Only_the_assignment_in_force_today_counts` — moved yesterday: old route loses it; change dated tomorrow: not yet; dated today: yes
  - `A_well_without_completions_is_reached_only_by_lease_or_operator`
  - `A_plugged_well_stays_with_its_last_assignment`
  - `Batteries_are_reached_four_ways` — direct, route, operator, through a visible well's current battery (foreman assignment reaches the battery its well flows to)
  - `Switching_back_to_everything_keeps_the_assignments`
  - `Assignments_of_one_tenant_are_invisible_to_another_on_both_tiers` (theory)
- [ ] **Step 2:** Run `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "FullyQualifiedName~AccessScopeTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement entities, mapping, migration, `AccessScope`. The selection is worked out once per scope instance and request.
- [ ] **Step 4:** Run the filter again. Expected: PASS. Run the EF tests project. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 2: Managing a user's access

**Files:**
- Create: `Application.Contracts/Access/{IUserAccessAppService.cs, UserAccessDtos.cs}`, `Application/Access/UserAccessAppService.cs`, `Domain/Access/AccessCleaner.cs`
- Modify: `OperatorsAppService`, `LeasesAppService`, `BatteriesAppService`, `ListsAppService` (delete paths), `en.json`, `ApiRoutesTests`
- Test: `Tenancy.Tests/Access/UserAccessAppServiceTests.cs`

**Interfaces — Produces:**
- `UserAccessDto { Guid UserId; bool IsLimited; List<Guid> OperatorIds, LeaseIds, RouteIds, BatteryIds, ForemanIds, SuperintendentIds }`
- `UserAccessSummaryDto { Guid UserId; bool IsLimited; int Operators, Leases, Routes, Batteries, Foremen, Superintendents }`
- `AccessPreviewDto { int Wells; int Batteries }`
- `MyAccessDto { bool IsLimited; List<AccessNameDto> Assigned }`, `AccessNameDto { AccessKind Kind; string Name }`
- `IUserAccessAppService`: `GetListAsync()` → `ListResultDto<UserAccessSummaryDto>` (limited users only); `GetAsync(Guid id)`; `UpdateAsync(Guid id, UserAccessDto input)`; `PreviewAsync(UserAccessDto input)`; `GetMineAsync()`
- Routes: `GET /api/app/user-access`, `GET /api/app/user-access/{id}`, `PUT /api/app/user-access/{id}`, `POST /api/app/user-access/preview`, `GET /api/app/user-access/mine`
- Codes: `WellStrap:Access:NotYourOwn` ("You cannot change your own access."), `WellStrap:Access:UnknownAssignment` ("One of the assignments no longer exists. Reload and try again.")
- `AccessCleaner.RemoveAsync(AccessKind kind, Guid targetId)`

- [ ] **Step 1:** Tests: update replaces the set and reads back; unknown user id is not found; a target id of the wrong kind or another tenant is `UnknownAssignment`; own id is `NotYourOwn`; all but `GetMineAsync` need `Users.Update` (`Permissions.Deny`); preview counts equal the scope's sets for that selection, and an unlimited preview counts everything; `GetMineAsync` names the assignments; the list has only limited users with counts by kind; deleting an assigned route, foreman, battery, lease and operator removes the assignment and leaves the user limited.
- [ ] **Step 2:** Run the filter `~UserAccessAppServiceTests`. Expected: FAIL (does not compile).
- [ ] **Step 3:** Implement. Pin the five routes in `ApiRoutesTests`.
- [ ] **Step 4:** Run the filter and `ApiRoutesTests`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 3: Wells inside the scope

**Files:**
- Modify: `IWellListQuery` / `EfCoreWellListQuery` (`WellListFilter` gains `IReadOnlyCollection<Guid>? OnlyWellIds`), `WellsAppService*.cs`, `Wells/Detail/WellDetailAppService.cs`, wells input DTOs, `en.json`
- Test: `Tenancy.Tests/Access/WellsAccessTests.cs`

**Interfaces — Produces:**
- Every `_wells.GetAsync(id)` in these services becomes `await Scope.WellAsync(id)`.
- Inputs `UpdateWellDto`, `RecordChangeDto`, `CorrectAssignmentDto`, `DeleteAssignmentInput`, `AddCompletionDto` gain `bool ConfirmLeavesAccess`.
- Codes: `WellStrap:Access:OutsideYourAccess` ("You can only add wells inside your own access."), `WellStrap:Access:WouldLeaveYourAccess` ("After this change the well will no longer be in your access.")

- [ ] **Step 1:** Tests, as a user limited to one route:
  - the list returns only their wells and the total matches; filters still apply inside it
  - `GetAsync`, `UpdateAsync`, `DeleteAsync`, wellbore and completion methods, and three representative well-detail methods (get, run string, add perforation) on an outside well throw `EntityNotFoundException`; on an inside well they work
  - a child id of an outside well passed with an inside well id is not found (completion, wellbore, string)
  - creating a well on another route is `OutsideYourAccess`; on their own route it is created
  - recording a change to another route is `WouldLeaveYourAccess`, and nothing is saved; with `ConfirmLeavesAccess` it is saved and the well is then not found for them; the same for a lease change by `UpdateAsync` for a user limited by lease, for correcting and for deleting a history row
  - a well moved onto their route by an unlimited user appears
  - an unlimited user's list and gets are unchanged
- [ ] **Step 2:** Run `~WellsAccessTests`. Expected: FAIL.
- [ ] **Step 3:** Implement. The leave check builds the would-be state and asks `WouldSeeAsync` before saving.
- [ ] **Step 4:** Run `~WellsAccessTests` and `~Wells`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 4: Gauging, equipment, tests and injection inside the scope

**Files:**
- Modify: `GaugingAppService`, `BatteryEquipmentAppService`, `WellTestsAppService`, `InjectionAppService`, `EntryCompletions`, their DTOs
- Test: `Tenancy.Tests/Access/EntriesAccessTests.cs`

**Interfaces — Produces:**
- Battery lists (`GaugingAppService.GetBatteriesAsync`, the test batteries list) return only visible batteries.
- Rows that name a well on a battery page carry `Guid? WellId` that is `null` when the user cannot open the well (test sheet rows already carry a well id; make it nullable where it is not).
- Codes: none new.

- [ ] **Step 1:** Tests, as a user limited to one foreman whose wells flow to battery A, with a foreign well also on A, and battery B outside:
  - gauging and test battery lists show A only, with A's own counts
  - A's gauging sheet, equipment and test sheet open whole; the foreign well is on the test sheet with a null well id; saving a test for it there works
  - B's sheet, save, close, recalculate and every equipment method (by battery id, and a tank or meter id of B passed with A's id) are not found
  - a well's tests and injection readings by well id: inside works, outside not found; add, change and delete by completion or entry id of an outside well are not found
  - the injection sheet lists only their injection wells; posting it with an outside completion slipped in is not found and saves nothing
  - an unlimited user sees both batteries as before
- [ ] **Step 2:** Run `~EntriesAccessTests`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `~EntriesAccessTests`, `~Gauging`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 5: Production and the lookups inside the scope

**Files:**
- Modify: `ProductionAppService`, `LeasesAppService`, `BatteriesAppService`, `LeaseWellCounter` use
- Test: `Tenancy.Tests/Access/ProductionAccessTests.cs`

- [ ] **Step 1:** Tests, same user as Task 4:
  - the month lists A only; its totals are A's
  - A's month opens whole, the foreign well's `WellId` null; B's month and B's recalculate are not found
  - a well's production and month by well id: inside works, outside not found
  - leases and batteries lists return only those with something the user can see, and a lease's well count counts only their wells; with the Setup permission the lists are whole
  - lease and battery get/update/delete by id are unchanged (they need Setup)
- [ ] **Step 2:** Run `~ProductionAccessTests`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `~ProductionAccessTests`, `~Production`, `~Operators`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 6: No service method without a decision

**Files:**
- Test: `Tenancy.Tests/Access/EveryServiceMethodTests.cs`

- [ ] **Step 1:** Write `Every_application_service_method_is_scoped_or_deliberately_open`: by reflection list every public method declared on the interfaces in `Application.Contracts` that extend `IApplicationService`. Each `Interface.Method` must appear in exactly one of two tables in the test: `Open` (with a reason string: Setup, lookups, demo data, tenant administration, access management) or `Scoped`, which maps the name to a call made as a limited user with nothing assigned, in a tenant with demo-like data, using real ids. Every `Scoped` call must throw `EntityNotFoundException` or return an empty list / zero total. A method in neither table fails the test with its name.
- [ ] **Step 2:** Run it. Expected: FAIL only if a method was missed in Tasks 3–5; fix the service, not the table.
- [ ] **Step 3:** Run it. Expected: PASS.
- [ ] **Step 4:** Commit.

### Task 7: Users column and the Access dialog

**Files:**
- Create: `react/src/features/users/{accessApi.ts, AccessDialog.tsx, AccessDialog.test.tsx, MultiPicker.tsx, MultiPicker.test.tsx, accessText.ts, accessTestData.ts}`
- Modify: `UsersPage.tsx`, `UsersPage.test.tsx`

**Interfaces — Produces:**
- `useAccessSummaries()`, `useUserAccess(userId)`, `useSaveUserAccess(userId)`, `useAccessPreview(selection)` (debounced by the caller), `accessSummaryText(summary | undefined): string`
- `MultiPicker({ label, options: {id, name}[], value: string[], onChange })` — a labelled combobox with removable chips, keyboard-usable

- [ ] **Step 1:** Tests:
  - `accessSummaryText`: "Everything"; "Limited: 2 routes, 1 foreman" (singular and plural, fixed order operators, leases, routes, batteries, foremen, superintendents); "Limited: nothing assigned"
  - Users page: the Access column from the summaries, the nothing-assigned text in amber; the Access action on every row but one's own, and absent without the update permission
  - dialog: opens on the user's saved state; "Everything" hides the pickers; choosing "Only what is assigned" shows six pickers loaded from operators, leases, batteries and the three lists; adding and removing chips; the preview line follows the selection ("This reaches 48 wells and 3 batteries", "1 well", "no wells"); Save puts the selection and closes; saving limited with nothing assigned asks "This user will see no wells" first; a server refusal is shown
  - `MultiPicker`: type to filter, Enter adds, Backspace on empty removes the last, chip button removes, already chosen options are not offered
- [ ] **Step 2:** Run `npx vitest run src/features/users`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run it. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 8: What a limited user sees

**Files:**
- Create: `react/src/features/access/{myAccess.ts, AccessNote.tsx, AccessNote.test.tsx, LeaveAccessDialog.tsx}`
- Modify: wells list page, gauging batteries page, test batteries page, Production page (note and empty state), battery pages that name wells (plain text when `wellId` is null), the well change, correct, delete-history and edit dialogs (the confirmation), the not-found page wording, their tests

**Interfaces — Consumes:** `GET /api/app/user-access/mine`; error code `WellStrap:Access:WouldLeaveYourAccess`; input flag `confirmLeavesAccess`.

- [ ] **Step 1:** Tests:
  - `AccessNote`: nothing for an unlimited user; "Your access is limited to: North Loop, South Loop (routes)." grouping by kind; with nothing assigned, "Nothing has been assigned to you yet. Ask an administrator."
  - the Wells list shows the note; with nothing assigned the empty state replaces the table; Gauging and Production say the same
  - battery month, test sheet: a well with a null id is text, not a link
  - recording a change: on `WouldLeaveYourAccess` the dialog "The well will leave your access" opens; "Go back" keeps the form; "Save and leave" resends with `confirmLeavesAccess: true` and navigates to `/wells`
  - creating a well: `OutsideYourAccess` shows its sentence in the form
  - the not-found page says "There is nothing at this address, or it is not in your access."
- [ ] **Step 2:** Run `npx vitest run src/features/access src/features/wells src/features/gauging src/features/production`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `npm test`, `npx tsc --noEmit -p .`. Expected: PASS, clean.
- [ ] **Step 5:** Commit.

### Task 9: Guide and wrap-up

**Files:** `docs/operations/first-run.md` (step 15), `docs/mockups/stage-5/README.md` (what was built differently), parent design open items, spec "As built".

- [ ] Guide step 15: upgrade (two tables, no new permission); create a user with a role that has Wells, Gauging and Production but not Setup; limit them to two demo routes and read the preview; sign in as them and check the count, an outside well by address, a battery with a foreign well named without a link, a move off the route with its confirmation, and the nothing-assigned state.
- [ ] Full `dotnet test` (background, poll), `npm test`, type check, build. Look at the Users page, the dialog and the limited Wells list rendered with sample data.
- [ ] Final review against the Review Focus list; fix Critical and Important findings test-first; ledger the rest.
