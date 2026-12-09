# Stage 7: Field Entry and Starter Roles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A narrower permission that lets a pumper enter fluid levels and correct a wellbore's location and directions without being able to edit the well, and four starter roles for every tenant.

**Architecture:** One new permission constant under Wells. Three fluid-level methods and one new location method check "this permission or the wider one" in the method body instead of by attribute. A data seed contributor creates the starter roles once per tenant and records that it did in a tenant setting. The front end widens two permission checks and adds a two-field dialog.

**Tech Stack:** ABP 11 / .NET 11 (permission definitions, `IPermissionChecker`, `IdentityRoleManager`, `IPermissionManager`, `ISettingManager`), React 19 + TanStack Query, Vitest, xUnit + Shouldly.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-7-field-entry-design.md`

## Global Constraints

- The old system is "research data" everywhere: code, comments, docs, commit messages. Nothing from it enters the repository.
- Commits are under Jeffrey Grizzle <jeffgrizzle77@gmail.com>. Ask before pushing or opening a pull request.
- Permission name: `WellStrap.Wells.FieldEntry`; label "Enter field readings on wells".
- Role names exactly: `Pumper`, `Engineer`, `Production clerk`, `Read only`. Matched to existing roles without regard to case.
- Holders of `WellStrap.Wells.Edit` lose nothing. No existing role's grants change.
- Every service method goes through `Scope` and passes `EveryServiceMethodTests`.
- Refusals use `AbpAuthorizationException`, as the attribute would.
- Tests first; a test is watched failing before its code is written.

## Review Focus

1. A holder of field entry only, calling the API directly: `UpdateWellboreAsync`, a string, perforation, plug, formation top, survey, `RecordChangeAsync`, `UpdateAsync` on the well. Each must be refused.
2. Deleting a fluid level with Edit but neither field entry nor Delete: refused, as today.
3. A tenant whose own role is named `pumper`, `PUMPER` or `Read Only`: left untouched, no duplicate created, the other roles still added.
4. The upgrade run twice, and run after a starter role was deleted or renamed: nothing added the second time.
5. The location dialog opened on a wellbore whose location is empty, and saved empty: stored as empty, other wellbore fields unchanged.

---

### Task 1: The permission and the rule on the server

**Files:**
- Modify: `src/WellheadDynamics.WellStrap.Application.Contracts/Permissions/WellStrapPermissions.cs`, `WellStrapPermissionDefinitionProvider.cs`
- Modify: `src/WellheadDynamics.WellStrap.Domain.Shared/Localization/WellStrap/en.json`
- Modify: `src/WellheadDynamics.WellStrap.Application/WellStrapAppService.cs` (helper), `Wells/Detail/WellDetailAppService.cs` (fluid levels), `Wells/WellsAppService.cs` (location)
- Modify: `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/WellDtos.cs`, `IWellsAppService.cs`
- Modify: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/ApiRoutesTests.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/FieldEntryTests.cs` (new)

**Interfaces — Produces:**
- `WellStrapPermissions.Wells.FieldEntry = "WellStrap.Wells.FieldEntry"`, a child of Wells, tenant side, defined before Edit.
- `protected Task WellStrapAppService.CheckAnyAsync(params string[] permissions)`: passes when any is granted, else throws `AbpAuthorizationException`.
- `SaveWellboreLocationDto { string? GeneralLocation; string? DrivingDirections }` with the same `StringLength` limits as `SaveWellboreDto`.
- `Task<WellOverviewDto> IWellsAppService.UpdateWellboreLocationAsync(Guid id, Guid wellboreId, SaveWellboreLocationDto input)`; route `PUT /api/app/wells/{id}/wellbore-location/{wellboreId}`.

- [ ] **Step 1: Write the failing tests** in `FieldEntryTests : WellDetailTestBase`, each in its own tenant, using `Permissions.Deny(...)`:
  - `With_field_entry_and_no_edit_fluid_levels_are_added_changed_and_deleted`: deny `Wells.Edit` and `Wells.Delete`; add, update, delete a fluid level; each returns the detail with the expected count.
  - `With_field_entry_and_no_edit_the_location_is_changed_and_nothing_else`: deny Edit; call `UpdateWellboreLocationAsync` with "4 mi NE of Loco Hills" and directions; overview shows both; total depth, county and kick-off point are as before.
  - `With_field_entry_and_no_edit_everything_else_on_a_well_is_refused`: deny Edit and Delete; `Should.ThrowAsync<AbpAuthorizationException>` for `UpdateWellboreAsync`, `AddStringAsync`, `AddPerforationAsync`, `AddPlugAsync`, `AddFormationTopAsync`, `AddSurveyAsync`, `RecordChangeAsync`, `UpdateAsync`, with valid inputs.
  - `With_edit_and_no_field_entry_everything_works_as_before`: deny FieldEntry; add and update a fluid level, change the location, and `UpdateWellboreAsync` still succeed.
  - `Deleting_a_fluid_level_needs_field_entry_or_delete`: deny FieldEntry and Delete (Edit granted) → refused; deny only FieldEntry → allowed; deny only Delete → allowed.
  - `With_neither_all_of_it_is_refused`: deny FieldEntry, Edit, Delete → add, update, delete fluid level and location all refused.
  - `A_limited_user_with_field_entry_is_refused_outside_their_access`: as a limited user with nothing assigned, add fluid level and change location throw `EntityNotFoundException`.
  - `An_empty_location_is_saved_empty`: both null → stored null.
  - In `ApiRoutesTests`: add `PUT /api/app/wells/{id}/wellbore-location/{wellboreId}` to the must-exist list.
- [ ] **Step 2:** Run `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter FullyQualifiedName~FieldEntryTests`. Expected: does not compile (`FieldEntry`, `UpdateWellboreLocationAsync` missing).
- [ ] **Step 3: Implement.** Add the constant, the definition and `"Permission:Wells.FieldEntry": "Enter field readings on wells"`. Add `CheckAnyAsync`. On `AddFluidLevelAsync` and `UpdateFluidLevelAsync` remove the method's `[Authorize]` and begin with `await CheckAnyAsync(Wells.FieldEntry, Wells.Edit)`; on `DeleteFluidLevelAsync`, `CheckAnyAsync(Wells.FieldEntry, Wells.Delete)`. Add `UpdateWellboreLocationAsync` (check FieldEntry or Edit; `Scope.WellAsync(id)`; set the two properties on `well.GetWellbore(wellboreId)`; save; return `BuildAsync(well)`). If the test permission checker or `EveryServiceMethodTests` needs the new method listed, add it as scoped.
- [ ] **Step 4:** Run the same filter, then `--filter "FullyQualifiedName~EveryServiceMethodTests|FullyQualifiedName~Wells"` and the route tests. Expected: PASS.
- [ ] **Step 5:** Commit: "Field entry permission: fluid levels and wellbore location without editing the well".

### Task 2: Starter roles

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Identity/StarterRoles.cs` (the four definitions), `StarterRolesDataSeedContributor.cs`
- Modify: `src/WellheadDynamics.WellStrap.Domain/Settings/WellStrapSettings.cs`, `WellStrapSettingDefinitionProvider.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/StarterRolesTests.cs` (new)

**Interfaces — Consumes:** `WellStrapPermissions.Wells.FieldEntry` from Task 1.
**Interfaces — Produces:**
- `StarterRoles.All : IReadOnlyList<StarterRole>` where `StarterRole(string Name, string[] Permissions)`:
  - Pumper: Wells, Wells.FieldEntry, Gauging, Gauging.Enter, Production
  - Engineer: Wells, Wells.FieldEntry, Wells.Edit, Wells.Delete, Gauging, Production
  - Production clerk: Wells, Gauging, Gauging.Enter, Gauging.Close, Production
  - Read only: Wells, Gauging, Production
- `WellStrapSettings.StarterRolesOffered = "WellStrap.StarterRolesOffered"` (tenant setting, default "false", not visible to clients).

- [ ] **Step 1: Write the failing tests:**
  - `A_new_tenant_has_the_four_starter_roles_with_their_permissions` (theory over both tiers): after `NewTenantAsync`, the tenant's roles include the four; for each, the granted WellStrap permissions (via `IPermissionManager.GetAllForRoleAsync`) equal `StarterRoles` exactly; none has Setup or DemoData.
  - `Seeding_again_adds_nothing`: run `IDataSeeder.SeedAsync(new DataSeedContext(tenantId))` twice more; role count unchanged.
  - `A_role_the_tenant_already_has_is_left_alone`: in a tenant, clear the offered setting and delete the four; create `pumper` (lower case) with only Wells; seed; `pumper` still has only Wells, there is one role whose name equals "pumper" ignoring case, and the other three exist.
  - `A_deleted_starter_role_is_not_restored`: delete `Read only`; seed; it is still absent.
  - `The_host_gets_no_starter_roles`: seeding with no tenant adds none of them.
- [ ] **Step 2:** Run `--filter FullyQualifiedName~StarterRolesTests`. Expected: does not compile.
- [ ] **Step 3: Implement.** The contributor returns at once when `context.TenantId` is null or the setting is "true" for the tenant. Otherwise, inside `ICurrentTenant.Change(context.TenantId)`, for each starter role with no existing role of that normalised name: create it with `IdentityRoleManager` (not default, not static, public) and grant each permission with `IPermissionManager.SetForRoleAsync(name, permission, true)`. Then set the setting to "true" for the tenant with `ISettingManager.SetForTenantAsync`. Define the setting in the provider.
- [ ] **Step 4:** Run the filter, then `--filter "FullyQualifiedName~TenantAdmin|FullyQualifiedName~TenantIsolation|FullyQualifiedName~Harness"`. Expected: PASS.
- [ ] **Step 5:** Commit: "Starter roles for every tenant: Pumper, Engineer, Production clerk, Read only".

### Task 3: The screens

**Files:**
- Modify: `react/src/features/wells/detail/FluidLevelsTab.tsx` and its test
- Create: `react/src/features/wells/LocationDialog.tsx`, `LocationDialog.test.tsx`
- Modify: `react/src/features/wells/api.ts` (`useSaveWellboreLocation`), `WellOverviewPage.tsx` and its test

**Interfaces — Consumes:** `PUT /api/app/wells/{id}/wellbore-location/{wellboreId}` with `{ generalLocation, drivingDirections }`.
**Interfaces — Produces:** `useSaveWellboreLocation(wellId)` taking `{ wellboreId, generalLocation, drivingDirections }`; `<LocationDialog wellId wellbore onClose />`.

- [ ] **Step 1: Write the failing tests:**
  - FluidLevelsTab: with only `WellStrap.Wells` and `WellStrap.Wells.FieldEntry`, "Add a fluid level", Edit and Delete are shown; with only `WellStrap.Wells`, none; with Edit and not FieldEntry or Delete, Add and Edit and no Delete (as today).
  - LocationDialog: titled "Location · Wellbore 1"; shows the two current values; Save sends exactly `{ generalLocation, drivingDirections }` to the location route and closes; clearing both sends nulls; a server refusal is shown and the dialog stays open.
  - WellOverviewPage: with FieldEntry and without Edit, the wellbore card has a **Location** button and no Edit, no "Record a change", no "Add wellbore"; choosing it opens the dialog. With Edit, the card has Edit and no Location button.
- [ ] **Step 2:** Run `npx vitest run src/features/wells`. Expected: the new tests FAIL.
- [ ] **Step 3: Implement.** In FluidLevelsTab: `canEdit = Edit || FieldEntry`, `canDelete = Delete || FieldEntry`. The dialog uses the existing dialog and text-area components and `useWellMutation`.
- [ ] **Step 4:** Run `npx vitest run src/features/wells` and `npx tsc -b`. Expected: PASS, clean.
- [ ] **Step 5:** Commit: "Fluid levels and a Location dialog for holders of field entry".

### Task 4: Guide and wrap-up

**Files:** `docs/operations/first-run.md` (step 17), `docs/mockups/stage-7/README.md` (what was built differently), the spec ("As built"), the parent design's open items.

- [ ] Guide step 17: upgrade (no new tables; one permission; four roles appear unless the names are taken); Roles lists them; a role's permissions show "Enter field readings on wells" under Wells; create a user with the seeded Pumper role (or add the permission to an existing Pumper role and remove Edit wells); as that user add a fluid level, use **Location**, and confirm Strings and Perforations have no buttons.
- [ ] Open items in the parent design: status changes still need Edit wells; run times, downtime and pumping unit inspections remain unbuilt.
- [ ] Full `dotnet test` (background, poll), `npm test`, type check, build. Look at the Fluid levels tab and the Location dialog rendered as a pumper.
- [ ] Final review against the Review Focus list; fix Critical and Important findings test-first; ledger the rest.
