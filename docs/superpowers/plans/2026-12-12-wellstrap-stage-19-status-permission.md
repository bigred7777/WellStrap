# Stage 19: a permission to change well status only Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task, inline. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A holder of "Change well status" can record a new status for a completion, limited to the statuses a tenant ticks, and can change nothing else about the well.

**Architecture:** A new permission `WellStrap.Wells.Status`; a new `WellsAppService.ChangeStatusAsync` that copies the row in force and replaces only status and comment before calling the existing `CompletionManager.RecordChangeAsync`; a boolean `StatusOnlyMaySet` on `CompletionStatus` (one migration, default true); a fifth starter role; a small React dialog and a tick in Setup.

**Tech Stack:** ABP 11, EF Core, React 19 + TanStack Query, Vitest, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-12-wellstrap-stage-19-status-permission-design.md`. Mockups: `docs/mockups/stage-19/`.

## Global Constraints

- Permission name `WellStrap.Wells.Status`, shown as "Change well status", listed between FieldEntry and Edit.
- Error code `WellStrap:Wells:StatusNotAllowed`, sentence: `"{Status}" cannot be set with the Change well status permission.`
- `StatusOnlyMaySet` defaults to true in the entity, the DTOs, the seed and the migration (existing rows true).
- A status change goes through `CompletionManager.RecordChangeAsync`; no second path for date rules or allocation.
- `EveryServiceMethodTests` and `ApiRoutesTests` list the new method and route.
- No real agency, form, state or equipment maker is named. The old system is "research data".
- Full `dotnet test` runs alone, with no file edits while it runs. No prettier. `git checkout react/tsconfig.tsbuildinfo` after `tsc -b`.

## Review Focus

1. A request to change status that also carries a battery or route: they are ignored, not applied.
2. The date given is earlier than the row in force: refused by the same rule as a full change, with the same sentence.
3. A status-only caller on a completion that is in an unticked status: may leave it for a ticked one.
4. An inactive status: refused for everyone, as in a full change.
5. A tenant that was offered starter roles before this stage: gains Foreman once; if it deletes Foreman it does not come back; a role already named Foreman is left alone.

---

### Task 1: The tick on a status

**Files:**
- Modify: `Domain/Lists/CompletionStatus.cs`, `Domain/Lists/DefaultListsDataSeedContributor.cs`, `Application.Contracts/Lists/ListDtos.cs`, `Application/Lists/ListsAppService.cs`, `EntityFrameworkCore/EntityFrameworkCore/WellStrapDbContext.cs`
- Create: migration `Stage19_StatusOnlyMaySet`
- Test: `Tenancy.Tests/Lists/ListsAppServiceTests.cs`

**Interfaces:**
- Produces: `CompletionStatus.StatusOnlyMaySet` (bool, default true); `StatusOnlyMaySet` on the status DTO and its save DTO (default true).

- [ ] **Step 1:** Failing tests: `A_new_status_may_be_set_by_status_only_users_unless_unticked` (create without the field → true; create with false → false; update flips it; the list returns it); `The_usual_statuses_start_ticked`.
- [ ] **Step 2:** Run `t test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "ListsAppServiceTests"`. Expected: FAIL (no such property).
- [ ] **Step 3:** Add the property (`= true`), map it in the service and DTOs, `HasDefaultValue(true)` in the model, add the migration; check its Up adds a non-null column with `defaultValue: true`.
- [ ] **Step 4:** Run the filter again: PASS. `dotnet ef migrations has-pending-model-changes`: none.
- [ ] **Step 5:** Commit `feat: a status can be closed to status-only users`.

### Task 2: The permission and the call

**Files:**
- Modify: `Application.Contracts/Permissions/WellStrapPermissions.cs`, `…PermissionDefinitionProvider.cs`, `Domain.Shared/Localization/WellStrap/en.json`, `Domain.Shared/WellStrapDomainErrorCodes.cs`, `Application.Contracts/Wells/IWellsAppService.cs`, `Application.Contracts/Wells/WellDtos.cs`, `Application/Wells/WellsAppService.cs`
- Test: `Tenancy.Tests/Wells/ChangeStatusTests.cs`, `Tenancy.Tests/Access/EveryServiceMethodTests.cs`, `HttpApi.Host.Tests/ApiRoutesTests.cs`

**Interfaces:**
- Produces:
  - `WellStrapPermissions.Wells.Status = "WellStrap.Wells.Status"`.
  - `class ChangeStatusDto { DateOnly EffectiveDate; Guid StatusId; [StringLength(same as SaveAssignmentDto.Comments)] string? Comments; }`
  - `Task<WellOverviewDto> ChangeStatusAsync(Guid id, Guid completionId, ChangeStatusDto input)` → `POST /api/app/wells/{id}/change-status/{completionId}` (pin whatever the auto route is in `ApiRoutesTests`).

- [ ] **Step 1:** Failing tests in `ChangeStatusTests`:
  - `Only_the_status_and_comment_change`: after the call the new row has the new status and comment and the same class, lift type, battery, area office, superintendent, foreman, engineer and route as the row before.
  - `The_row_copied_is_the_one_in_force_on_the_date` (two earlier rows; the later one's values are carried).
  - `It_needs_the_status_permission_or_edit` (deny both → authorization exception; grant either → works).
  - `A_status_only_caller_cannot_set_an_unticked_status` (code `WellStrap:Wells:StatusNotAllowed`, data `Status` = the status name); `…but_can_leave_one`; `Edit_wells_can_set_any_status_this_way`.
  - `An_inactive_status_is_refused_for_everyone`; `A_date_before_the_row_in_force_is_refused_as_in_a_full_change` (same code as `RecordChangeAsync` gives).
  - `A_well_outside_the_callers_access_is_not_found`.
  - `Allocation_is_redone_from_the_date` (a shut-in status takes the well out of the day's shares, as `AllocationTriggerTests` does for a full change).
- [ ] **Step 2:** Run `--filter "ChangeStatusTests"`. Expected: FAIL (method missing).
- [ ] **Step 3:** Implement: `CheckAnyAsync(Wells.Status, Wells.Edit)`; `GetPairAsync`; find the assignment in force on `input.EffectiveDate` (latest dated on or before it; none → the same refusal a full change gives for a date before the first row); `values = row.ToValues() with { StatusId = input.StatusId, Comments = input.Comments }`; when the caller lacks Edit and the status is not `StatusOnlyMaySet` → `BusinessException(StatusNotAllowed).WithData("Status", name)`; then exactly the body of `RecordChangeAsync` from the manager call on (no `CheckStaysAsync`: status does not bear on access). Add the permission, its name, the error code and sentence; add the guard and route entries.
- [ ] **Step 4:** Run `--filter "ChangeStatusTests|EveryServiceMethod"` and the Host `ApiRoutesTests`. Expected: PASS.
- [ ] **Step 5:** Commit `feat: change a well's status without editing the well`.

### Task 3: Starter roles

**Files:**
- Modify: `Domain/Identity/StarterRoles.cs`, `Domain/Identity/StarterRolesDataSeedContributor.cs`
- Test: `Tenancy.Tests/StarterRolesTests.cs`

**Interfaces:**
- Produces: `StarterRoles.All` gains `Foreman` (Pumper's permissions + `WellStrap.Wells.Status`); Engineer gains `WellStrap.Wells.Status`. The offered marker holds the names offered, comma-separated; the old value `"true"` means Pumper, Engineer, Production clerk, Read only.

- [ ] **Step 1:** Failing tests: `A_new_tenant_has_a_foreman_who_may_change_status`; `A_tenant_offered_the_first_four_gains_foreman_once` (set the marker to `"true"`, delete nothing, seed → Foreman exists, Engineer's permissions untouched; delete Foreman, seed again → still absent); `A_role_already_named_foreman_is_left_alone`.
- [ ] **Step 2:** Run `--filter "StarterRolesTests"`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run: PASS.
- [ ] **Step 5:** Commit `feat: a Foreman starter role that may change well status`.

### Task 4: React: the dialog and the tick

**Files:**
- Create: `react/src/features/wells/ChangeStatusDialog.tsx`, `ChangeStatusDialog.test.tsx`
- Modify: `react/src/features/wells/api.ts` (`useChangeStatus(wellId, completionId)`), `WellOverviewPage.tsx` + test, `lib/api/errors.ts`, `features/setup/api.ts`, `ListsPage.tsx`, `ListEntryDialog.tsx` + tests, `features/setup/testData.ts`

- [ ] **Step 1:** Failing tests:
  - Overview: with `WellStrap.Wells.Status` only → a "Change status" button and no "Record a change", "Edit", "Correct" or "Delete"; with Edit → as today and no "Change status"; with neither → no button.
  - Dialog: titled `Change status · {well}`; From starts on `todayIso()`; Status offers active statuses with `statusOnlyMaySet` and not the current one; sends exactly `{ effectiveDate, statusId, comments }` to the new route; closes on success; shows a refusal's sentence and stays open.
  - Setup: the Statuses list has a column "Status-only users may set" with Yes/No; the status dialog has the tick "May be set by someone who can only change status", on for a new status, and saves it.
- [ ] **Step 2:** Run `npx vitest run src/features/wells src/features/setup`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run again: PASS; `npx tsc -b` clean.
- [ ] **Step 5:** Commit `feat(react): a Change status dialog and the tick in Setup`.

### Task 5: Docs, website pictures, whole-suite checks

**Files:**
- Modify: `docs/operations/first-run.md` (step 27), the stage 19 design ("13. As built"), the parent design (stage row 19; the open item on status change), `website/screens.html` + `website/images/mockups/` (the three stage 19 pictures)

- [ ] **Step 1:** Screenshots of the overview button, the dialog and the Setup list at desktop and phone width; fix what they show.
- [ ] **Step 2:** Write the docs; regenerate the website screens page.
- [ ] **Step 3:** `cd react && npm test && npx tsc -b && npm run build`; `dotnet test` alone; `dotnet ef migrations has-pending-model-changes`.
- [ ] **Step 4:** Self-review against the design; fix Critical/Important test-first; ledger minors.
- [ ] **Step 5:** Commit `docs: stage 19 as built, guide step 27, and its screens on the website`.
