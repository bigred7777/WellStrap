# WellStrap Stage 1B: Wells Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A tenant can keep its operators, leases, wells, wellbores and completions in WellStrap, with a dated status and assignment history, tenant-managed lists, a well list, a well overview, and one-step demo data.

**Architecture:** New tenant-side entities in the existing ABP domain, one EF Core migration, application services exposed through ABP's conventional controllers under `/api/app/...`, and three React feature folders (`setup`, `wells`, `demo-data`) that follow the stage 1A feature pattern (`api.ts`, page, dialog, tests with msw). A completion's current state is always read from its latest assignment; nothing copies it.

**Tech Stack:** ABP 11.0.0, .NET 11, EF Core, SQL Server (SQLite in tests), xUnit, Shouldly; React 19, TypeScript, TanStack Router and Query, Tailwind v4, Vitest, Testing Library, msw 3; npm.

**Spec:** `docs/superpowers/specs/2026-12-07-wellstrap-stage-1b-wells-design.md` (refines `docs/superpowers/specs/2026-12-07-wellstrap-design.md`).

## Global Constraints

- Every new entity implements `IMultiTenant`, has a `Guid` key, and lives in the tenant's database. Table names start with `Ws`.
- Operators, leases, wells, wellbores, completions and batteries derive from ABP's full-audited base (soft delete). Lists and assignments derive from the audited base (hard delete).
- A unique index on a soft-deleted entity carries the filter `[IsDeleted] = 0`, so a deleted record's name or number can be reused.
- No name is ever a key or copied onto another record. References are by `Guid`.
- No triggers, stored procedures, views or computed "current" columns.
- Depths and elevations are feet (`decimal(9,2)`). Coordinates are decimal degrees (`decimal(9,6)`). Interests are fractions 0 to 1 (`decimal(9,8)`).
- A rule violation throws `BusinessException` with a code from `WellStrapDomainErrorCodes` (Task 1). Codes have the form `WellStrap:<Area>:<Rule>`.
- The producing interval is `Completion` in code. On screen the word comes from one constant, `terms.completion`, in `react/src/lib/terms.ts`.
- Nothing from the research data enters the repository: no rows, names or identifiers, and no mention of its former name. Refer to it only as "research data".
- Front end uses npm. Commands run from `react/`: `npm test`, `npm run typecheck`.
- .NET tests: `dotnet test` from the repository root runs every project.
- Commits are authored by the owner's configured git identity. Do not push; the owner says when.

## Review Focus

1. **API number typed with punctuation** (`42-501-12345`, spaces): a person expects it accepted and stored as digits. Test in Task 3.
2. **API number uniqueness across lengths**: `4250112345` and `425011234500` are the same well; the second is refused. A deleted well's number can be reused. Tests in Task 3 and Task 5.
3. **Filters met by different completions**: a well whose completion 1 is Active on route A and completion 2 is Shut-in on route B must not match "Shut-in + route A". All filters must be met by the same completion. Test in Task 6.
4. **Search text containing `%`, `_` or `[`**: treated as literal characters, not wildcards. Test in Task 6.
5. **Loading demo data twice at once**: the second request is refused and leaves no partial data. Test in Task 7.

---

### Task 1: Lists, permissions and default list seeding

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Lists/ListKind.cs`, `src/WellheadDynamics.WellStrap.Domain.Shared/WellStrapDomainErrorCodes.cs` (extend if it exists)
- Create: `src/WellheadDynamics.WellStrap.Domain/Lists/{ListItem,CompletionStatus,CompletionClass,LiftType,DefaultListsDataSeedContributor}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Lists/{IListsAppService,ListItemDto,SaveListItemDto,CompletionStatusDto,SaveCompletionStatusDto,CompletionClassDto,SaveCompletionClassDto,LiftTypeDto,SaveLiftTypeDto}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application/Lists/ListsAppService.cs`
- Modify: `src/WellheadDynamics.WellStrap.Application.Contracts/Permissions/{WellStrapPermissions,WellStrapPermissionDefinitionProvider}.cs`
- Modify: `src/WellheadDynamics.WellStrap.EntityFrameworkCore/EntityFrameworkCore/WellStrapDbContext.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Lists/ListsAppServiceTests.cs`

**Interfaces:**
- Produces:
  - `enum ListKind { Field = 1, AreaOffice = 2, Superintendent = 3, Foreman = 4, Engineer = 5, Route = 6, WellGroup = 7 }`
  - `ListItem(Guid id, ListKind kind, string name)` with `Kind`, `Name` (max 64), `IsActive`, `SortOrder`; `CompletionStatus` (`Code` max 8, `Name` max 64, `IsProducing`, `IncludeInAllocation`, `InjectionReportingRequired`, `IsActive`, `SortOrder`); `CompletionClass` (`Code`, `Name`, `IsProducing`, `IsInjection`, `IsActive`, `SortOrder`); `LiftType` (`Code`, `Name`, `IsActive`, `SortOrder`). Tables `WsListItems`, `WsCompletionStatuses`, `WsCompletionClasses`, `WsLiftTypes`. Unique per tenant: (`Kind`, `Name`) and each `Code`.
  - Permissions, all `MultiTenancySides.Tenant`: `WellStrap.Wells`, `WellStrap.Wells.Edit`, `WellStrap.Wells.Delete`, `WellStrap.Setup`, `WellStrap.DemoData`.
  - Error codes: `WellStrap:Lists:DuplicateName`, `WellStrap:Lists:DuplicateCode`, `WellStrap:Lists:InUse`.
  - `IListsAppService`: `GetItemsAsync(ListKind kind, bool includeInactive)`, `CreateItemAsync(SaveListItemDto)`, `UpdateItemAsync(Guid id, SaveListItemDto)`, `DeleteItemAsync(Guid id)`, and the same four for statuses, classes and lift types (`GetStatusesAsync(bool includeInactive)` and so on). Reads need `WellStrap.Wells`; writes need `WellStrap.Setup`. Results are ordered by `SortOrder`, then `Name`.
  - `IListUsageChecker` in Domain with `Task<bool> IsInUseAsync(ListKind kind, Guid id)`, `IsStatusInUseAsync`, `IsClassInUseAsync`, `IsLiftTypeInUseAsync`. Task 1 registers an implementation that returns false; Task 4 replaces it.

- [ ] **Step 1: Write the failing tests** in `ListsAppServiceTests` (base: `WellStrapTenancyTestBase`, inside a tenant created as in `TenantIsolationTests`):

```csharp
[Fact] public async Task New_tenant_starts_with_the_default_lists()
// statuses: codes A, SI, TA, PA, SOLD with names Active, Shut-in, Temporarily abandoned, Plugged and abandoned, Sold;
//   only A has IsProducing and IncludeInAllocation
// classes: OIL, GAS, WIW, WDW, WSW (Oil, Gas, Water injection, Water disposal, Water supply);
//   OIL and GAS producing; WIW and WDW injection
// lift types: FLOW, ROD, ESP, GL, PL, PCP (Flowing, Rod pump, ESP, Gas lift, Plunger lift, Progressing cavity pump)
[Fact] public async Task Duplicate_name_in_the_same_list_is_refused()        // code WellStrap:Lists:DuplicateName
[Fact] public async Task Same_name_in_two_different_lists_is_allowed()       // Foreman "Pat Lee" and Engineer "Pat Lee"
[Fact] public async Task Duplicate_status_code_is_refused()                  // WellStrap:Lists:DuplicateCode
[Fact] public async Task Inactive_entries_are_left_out_unless_asked_for()
[Fact] public async Task Lists_of_one_tenant_are_not_visible_to_another()
[Fact] public async Task Tenant_admin_role_holds_all_five_permissions()
[Fact] public async Task Seeding_twice_does_not_duplicate_the_defaults()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter Lists`. Expected: FAIL to compile (types missing).
- [ ] **Step 3: Implement** the entities, EF mapping, permission definitions and `ListsAppService`. `DefaultListsDataSeedContributor` is an `IDataSeedContributor` that does nothing for the host (`context.TenantId == null`) and for a tenant inserts each default only when its code is absent.
- [ ] **Step 4: Run** the same command. Expected: PASS, 8 tests.
- [ ] **Step 5: Commit** `feat: add tenant lists, well permissions and default list seeding`.

---

### Task 2: Operators, leases and batteries

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Operators/{Operator,Lease,Battery}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Operators/{IOperatorsAppService,ILeasesAppService,IBatteriesAppService}.cs` and their `Dto`/`Save...Dto` types
- Create: `src/WellheadDynamics.WellStrap.Application/Operators/{OperatorsAppService,LeasesAppService,BatteriesAppService}.cs`
- Modify: `WellStrapDbContext.cs`, `WellStrapDomainErrorCodes.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Operators/SetupAppServiceTests.cs`

**Interfaces:**
- Consumes: permissions and error-code class from Task 1.
- Produces:
  - `Operator`: `Name` (max 64, unique), `LeaseIdLabel`, `WellIdLabel`, `AuxId1Label`, `AuxId2Label` (max 32, nullable), `IsActive`. Table `WsOperators`.
  - `Lease`: `OperatorId`, `Name` (max 64, unique within operator), `OfficialName` (max 128), `RegulatoryId` (max 32), `CompanyLeaseId` (max 64), `Comments`. Table `WsLeases`.
  - `Battery`: `OperatorId`, `Name` (max 64, unique within tenant), `IsActive`. Table `WsBatteries`.
  - Each service: `GetListAsync(...)`, `GetAsync(Guid)`, `CreateAsync`, `UpdateAsync(Guid, ...)`, `DeleteAsync(Guid)`. `ILeasesAppService.GetListAsync(Guid? operatorId)`. `LeaseDto` carries `OperatorName` and `WellCount`. Reads need `WellStrap.Wells`; writes need `WellStrap.Setup`.
  - Codes: `WellStrap:Operators:DuplicateName`, `WellStrap:Operators:HasLeasesOrBatteries`, `WellStrap:Leases:DuplicateName`, `WellStrap:Leases:HasWells`, `WellStrap:Batteries:DuplicateName`, `WellStrap:Batteries:InUse`.
  - `IBatteryUsageChecker.IsInUseAsync(Guid batteryId)` and `ILeaseWellCounter.CountAsync(IEnumerable<Guid> leaseIds)` in Domain, with stub implementations returning false and zero; Tasks 3 and 4 replace them.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public async Task Duplicate_operator_name_is_refused()
[Fact] public async Task Lease_names_repeat_across_operators_but_not_within_one()
[Fact] public async Task Operator_with_a_lease_cannot_be_deleted()           // WellStrap:Operators:HasLeasesOrBatteries
[Fact] public async Task Operator_with_a_battery_cannot_be_deleted()
[Fact] public async Task Deleted_operator_name_can_be_used_again()
[Fact] public async Task Renaming_an_operator_changes_the_name_shown_on_its_leases()
[Fact] public async Task Battery_name_is_unique_across_the_tenant()
[Fact] public async Task Writes_without_the_setup_permission_are_refused()   // AbpAuthorizationException
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter Setup`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 8 tests.
- [ ] **Step 5: Commit** `feat: add operators, leases and batteries`.

---

### Task 3: Well and wellbore

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Wells/{DepthReference,ApiNumber}.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/{Well,Wellbore,WellManager}.cs`
- Modify: `WellStrapDbContext.cs`, `WellStrapDomainErrorCodes.cs`; replace the `ILeaseWellCounter` stub
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/{ApiNumberTests,WellTests}.cs`, `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/WellManagerTests.cs`

**Interfaces:**
- Produces:
  - `enum DepthReference { KellyBushing = 1, GroundLevel = 2, DerrickFloor = 3 }`
  - `static class ApiNumber`: `static string? Normalize(string? input)` (strips everything but digits; null or empty gives null; throws `WellStrap:Wells:InvalidApiNumber` unless 10, 12 or 14 digits) and `static string WellPart(string normalized)` (first 10 digits).
  - `Well` (aggregate root, table `WsWells`): `LeaseId`, `WellNumber` (max 16, unique within lease), `OfficialWellNumber` (max 64), `ApiNumber` (max 14), `ApiWellPart` (max 10, unique within tenant when not null), `State` (2 upper-case letters), `County` (max 64), `CompanyWellId`, `RegulatoryId`, `AuxId1`, `AuxId2`, `WellGroupId`, `Comments`, `IReadOnlyCollection<Wellbore> Wellbores`. Methods: `SetApiNumber(string?)`, `SetState(string?)`, `Wellbore AddWellbore(Guid id)` (next number), `RemoveWellbore(Guid id)` (throws `WellStrap:Wells:LastWellbore`).
  - `Wellbore` (entity, table `WsWellbores`): `WellId`, `Number` (unique within well), `Name`, `Latitude`, `Longitude`, `Section`, `Block`, `Survey`, `FootageCalls`, `GeneralLocation`, `DrivingDirections`, `GroundElevation`, `KellyBushingHeight`, `DepthReference?`, `TotalDepth`, `PlugBackDepth`, `KickOffPoint`, `EndOfCurve`, `IsHorizontal`, `Comments`. Methods: `SetCoordinates(decimal? lat, decimal? lon)` (`WellStrap:Wells:CoordinatesIncomplete` when only one is given; `WellStrap:Wells:CoordinatesOutOfRange` outside ±90 / ±180), `SetDepths(decimal? total, decimal? plugBack)` (`WellStrap:Wells:PlugBackBelowTotalDepth`).
  - `WellManager` (domain service): `Task<Well> CreateAsync(Guid leaseId, string wellNumber, string? apiNumber)` (creates the well with wellbore 1; checks lease exists, well number and API uniqueness), `Task ChangeIdentityAsync(Well well, string wellNumber, string? apiNumber)`. Codes: `WellStrap:Wells:DuplicateWellNumber`, `WellStrap:Wells:DuplicateApiNumber`, `WellStrap:Wells:LeaseNotFound`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// ApiNumberTests
[Theory]
[InlineData("42-501-12345", "4250112345")]
[InlineData(" 42 501 12345 00 ", "425011234500")]
[InlineData("42501123450001", "42501123450001")]
public void Normalize_keeps_only_digits(string input, string expected)
[Theory] [InlineData("123")] [InlineData("42501123456")] [InlineData("4250112345000012")]
public void Normalize_refuses_other_lengths(string input)
[Fact] public void Normalize_of_blank_is_null()

// WellTests
[Fact] public void New_well_has_wellbore_number_1()
[Fact] public void Second_wellbore_is_number_2()
[Fact] public void Last_wellbore_cannot_be_removed()
[Fact] public void Plug_back_depth_below_total_depth_is_refused()   // SetDepths(8000, 8500)
[Fact] public void Latitude_without_longitude_is_refused()
[Fact] public void State_is_stored_upper_case_and_must_be_two_letters()

// WellManagerTests
[Fact] public async Task Duplicate_well_number_on_the_same_lease_is_refused()
[Fact] public async Task Same_well_number_on_another_lease_is_allowed()
[Fact] public async Task Api_numbers_that_share_their_first_ten_digits_are_the_same_well()
[Fact] public async Task Two_wells_without_an_api_number_are_allowed()
[Fact] public async Task Lease_with_a_well_cannot_be_deleted()       // WellStrap:Leases:HasWells
```

- [ ] **Step 2: Run** `dotnet test --filter "ApiNumber|WellTests|WellManager"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 17 test cases.
- [ ] **Step 5: Commit** `feat: add wells and wellbores`.

---

### Task 4: Completions and dated assignments

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/{Completion,CompletionAssignment,AssignmentValues,CompletionManager}.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/{ListUsageChecker,BatteryUsageChecker}.cs` (replace the stubs)
- Modify: `WellStrapDbContext.cs`, `WellStrapDomainErrorCodes.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/CompletionTests.cs`, `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/CompletionManagerTests.cs`

**Interfaces:**
- Consumes: `Well`, `Wellbore` (Task 3); list entities and usage-checker interfaces (Tasks 1, 2).
- Produces:
  - `record AssignmentValues(Guid StatusId, Guid? ClassId, Guid? LiftTypeId, Guid? BatteryId, Guid? AreaOfficeId, Guid? SuperintendentId, Guid? ForemanId, Guid? EngineerId, Guid? RouteId, string? Comments)`
  - `Completion` (aggregate root, table `WsCompletions`): `WellId`, `WellboreId`, `Number` (unique within wellbore), `Name` (max 64), `FieldId`, `RegulatoryId`, `RegulatoryLeaseName`, `RegulatoryWellNumber`, `WorkingInterest`, `NetOilInterest`, `NetGasInterest`, `OilGravity`, `WaterSpecificGravity`, `GasSpecificGravity`, `AuxId1`, `AuxId2`, `Comments`, `IReadOnlyCollection<CompletionAssignment> Assignments`. Methods: `SetInterests(decimal? working, decimal? netOil, decimal? netGas)` (`WellStrap:Completions:InterestOutOfRange` outside 0..1), `CompletionAssignment RecordChange(Guid id, DateOnly effectiveDate, AssignmentValues values, DateOnly today)`, `CorrectAssignment(Guid assignmentId, DateOnly effectiveDate, AssignmentValues values, DateOnly today)`, `RemoveAssignment(Guid assignmentId)`, `CompletionAssignment Current` (latest effective date).
  - `CompletionAssignment` (entity, table `WsCompletionAssignments`): `CompletionId`, `EffectiveDate`, and the `AssignmentValues` fields. Unique (`CompletionId`, `EffectiveDate`). Index (`CompletionId`, `EffectiveDate` descending).
  - `CompletionManager`: `Task<Completion> CreateAsync(Well well, Guid wellboreId, string? name, DateOnly effectiveDate, AssignmentValues first)` (next number within the wellbore; verifies every referenced id exists in the tenant, is of the right list kind, and is active), `Task RecordChangeAsync(Completion, DateOnly, AssignmentValues)`, `Task CorrectAsync(Completion, Guid assignmentId, DateOnly, AssignmentValues)` (a correction may keep an entry that has since been made inactive), `Task DeleteAsync(Completion)` (`WellStrap:Completions:LastCompletion` when it is the wellbore's only one).
  - Codes: `WellStrap:Completions:DuplicateEffectiveDate`, `WellStrap:Completions:FutureEffectiveDate`, `WellStrap:Completions:LastAssignment`, `WellStrap:Completions:UnknownReference`, `WellStrap:Completions:InactiveReference`, `WellStrap:Completions:WrongListKind`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// CompletionTests (today = 2026-12-07)
[Fact] public void Current_is_the_assignment_with_the_latest_effective_date()
// record 2026-03-01, then 2026-09-15, then 2026-06-01 (out of order) -> Current.EffectiveDate == 2026-09-15
[Fact] public void Two_assignments_on_the_same_date_are_refused()
[Fact] public void Effective_date_after_today_is_refused()
[Fact] public void Correcting_an_entry_onto_another_entrys_date_is_refused()
[Fact] public void The_last_assignment_cannot_be_removed()
[Fact] public void Interest_above_one_is_refused()

// CompletionManagerTests
[Fact] public async Task New_completion_takes_the_next_number_in_its_wellbore()
[Fact] public async Task Foreman_id_given_as_route_is_refused()             // WrongListKind
[Fact] public async Task Inactive_status_is_refused_for_a_new_change()      // InactiveReference
[Fact] public async Task Correction_may_keep_an_entry_that_became_inactive()
[Fact] public async Task Status_in_use_cannot_be_deleted()                  // WellStrap:Lists:InUse
[Fact] public async Task Battery_in_use_cannot_be_deleted()                 // WellStrap:Batteries:InUse
[Fact] public async Task The_only_completion_of_a_wellbore_cannot_be_deleted()
```

- [ ] **Step 2: Run** `dotnet test --filter "Completion"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 13 tests.
- [ ] **Step 5: Commit** `feat: add completions with dated assignments`.

---

### Task 5: Wells application service and migration

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/{IWellsAppService,WellOverviewDto,WellboreDto,CompletionDto,AssignmentDto,CreateWellDto,UpdateWellDto,SaveWellboreDto,SaveCompletionDto,SaveAssignmentDto,NamedRef}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application/Wells/WellsAppService.cs`
- Create: migration `AddWells` in `src/WellheadDynamics.WellStrap.EntityFrameworkCore/Migrations/`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/{WellsAppServiceTests,WellIsolationTests}.cs`

**Interfaces:**
- Consumes: `WellManager`, `CompletionManager` and entities (Tasks 3, 4).
- Produces `IWellsAppService` (route `/api/app/wells`):
  - `Task<WellOverviewDto> CreateAsync(CreateWellDto)`: well fields, first wellbore fields, first completion fields, `EffectiveDate`, assignment fields. One unit of work.
  - `Task<WellOverviewDto> GetAsync(Guid id)`: the well with `Lease` and `Operator` as `NamedRef(Guid Id, string Name)`, its wellbores, and under each its completions with `Current` and `History` (newest first). Every list reference is a `NamedRef` plus `IsActive`.
  - `UpdateAsync(Guid id, UpdateWellDto)`, `DeleteAsync(Guid id)`
  - `AddWellboreAsync(Guid wellId, SaveWellboreDto)`, `UpdateWellboreAsync(Guid wellId, Guid wellboreId, SaveWellboreDto)`, `DeleteWellboreAsync(Guid wellId, Guid wellboreId)`
  - `AddCompletionAsync(Guid wellId, Guid wellboreId, SaveCompletionDto)` (includes first assignment), `UpdateCompletionAsync(Guid wellId, Guid completionId, SaveCompletionDto)`, `DeleteCompletionAsync(Guid wellId, Guid completionId)`
  - `RecordChangeAsync(Guid wellId, Guid completionId, SaveAssignmentDto)`, `CorrectAssignmentAsync(Guid wellId, Guid completionId, Guid assignmentId, SaveAssignmentDto)`, `DeleteAssignmentAsync(Guid wellId, Guid completionId, Guid assignmentId)`
  - Reads need `WellStrap.Wells`; create/update/record need `WellStrap.Wells.Edit`; the four deletes need `WellStrap.Wells.Delete`.
  - "Today" comes from ABP's `IClock`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// WellsAppServiceTests
[Fact] public async Task Create_makes_well_wellbore_completion_and_first_assignment_together()
[Fact] public async Task Failed_create_leaves_nothing_behind()               // bad status id -> no well row
[Fact] public async Task Overview_lists_history_newest_first_and_names_every_reference()
[Fact] public async Task Renaming_a_foreman_changes_the_name_on_the_overview()
[Fact] public async Task Inactive_foreman_still_shows_on_the_well_that_uses_it()
[Fact] public async Task Deleting_a_well_removes_its_wellbores_completions_and_assignments()
[Fact] public async Task Deleted_wells_api_number_can_be_used_by_a_new_well()
[Fact] public async Task Edit_without_the_edit_permission_is_refused()
[Fact] public async Task Delete_needs_the_delete_permission_not_just_edit()

// WellIsolationTests (shared and dedicated tenants, as in TenantIsolationTests)
[Fact] public async Task Shared_tenants_cannot_see_each_others_wells()
[Fact] public async Task Shared_tenant_cannot_load_or_change_another_tenants_well_by_id()
[Fact] public async Task Dedicated_tenants_wells_are_stored_in_its_own_database()   // count rows in the tenant's file and in the central file
[Fact] public async Task Same_api_number_may_exist_in_two_tenants()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "WellsAppService|WellIsolation"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement** the service and DTOs.
- [ ] **Step 4: Add the migration:** `dotnet ef migrations add AddWells --project src/WellheadDynamics.WellStrap.EntityFrameworkCore --startup-project src/WellheadDynamics.WellStrap.DbMigrator`. Expected: a migration that creates the eleven `Ws...` tables from Tasks 1 to 4 and nothing else. Read it; no table outside this stage may change.
- [ ] **Step 5: Run** `dotnet test`. Expected: PASS, all projects.
- [ ] **Step 6: Commit** `feat: add the wells service and the wells migration`.

---

### Task 6: Well list query

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/{WellListInput,WellListItemDto}.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/IWellListQuery.cs`, `src/WellheadDynamics.WellStrap.EntityFrameworkCore/Wells/EfCoreWellListQuery.cs`
- Modify: `IWellsAppService` / `WellsAppService` (add `GetListAsync`); `WellStrapDbContext.cs` if an index is added (then a second migration `AddWellListIndexes`)
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/WellListTests.cs`

**Interfaces:**
- Produces:
  - `WellListInput : PagedAndSortedResultRequestDto` with `Filter`, `OperatorId`, `LeaseId`, `StatusId`, `ClassId`, `LiftTypeId`, `RouteId`, `ForemanId`, `State`. `MaxResultCount` default 25, maximum 100.
  - `WellListItemDto`: `Id`, `LeaseName`, `WellNumber`, `OperatorName`, `ApiNumber`, `County`, `State`, `CompletionCount`, and for the lowest-numbered completion: `StatusName`, `StatusCode`, `ClassName`, `LiftTypeName`, `BatteryName`, `RouteName`, `ForemanName`.
  - `Task<PagedResultDto<WellListItemDto>> GetListAsync(WellListInput)` at `GET /api/app/wells`.
  - Sortable by `leaseName` (default), `wellNumber`, `operatorName`, `apiNumber`, `county`, `state`, `statusName`. Every sort ends with lease name, well number, id, so pages are stable. An unknown sort field is refused with `WellStrap:Wells:UnknownSortField`.

**Approach (decided, because the two databases differ):** "current assignment" is expressed as a join on a correlated maximum, `a.EffectiveDate == assignments.Where(x => x.CompletionId == c.Id).Max(x => x.EffectiveDate)`. Do not use `OrderByDescending(...).First()` inside the projection: SQL Server turns it into `APPLY`, which SQLite cannot run. Text search uses `EF.Functions.Like` with `%`, `_` and `[` escaped. `Filter` matches lease name, well number, or API digits (the filter text with non-digits removed, when at least 3 digits remain).

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public async Task One_row_per_well_even_with_two_completions()        // CompletionCount == 2, values from completion 1
[Fact] public async Task Row_shows_the_current_assignment_not_an_older_one()
[Fact] public async Task Filter_matches_lease_well_number_or_api_with_or_without_dashes()
[Fact] public async Task Percent_and_underscore_in_the_filter_are_literal()  // lease "50%_Draw" found by "50%_"; "5___Draw" finds nothing
[Fact] public async Task All_filters_must_be_met_by_the_same_completion()    // Review Focus 3
[Fact] public async Task A_well_matches_when_its_second_completion_matches()
[Fact] public async Task Paging_through_a_sort_with_ties_returns_every_well_exactly_once()
[Fact] public async Task Unknown_sort_field_is_refused()
[Fact] public async Task Page_size_above_100_is_refused()
[Fact] public async Task Deleted_wells_are_not_listed()
[Fact] public async Task First_page_of_5000_wells_with_a_filter_and_a_sort_returns_within_2_seconds()
// builds 5,000 wells directly through the repositories, warms up once, then times one call
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter WellList`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 11 tests.
- [ ] **Step 5: Commit** `feat: add the well list query`.

---

### Task 7: Demo data generator

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/DemoData/{DemoDataPlan,DemoDataPlanBuilder,DemoDataLoader}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/DemoData/{IDemoDataAppService,DemoDataStatusDto}.cs`, `src/WellheadDynamics.WellStrap.Application/DemoData/DemoDataAppService.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/DemoData/DemoDataPlanBuilderTests.cs`, `test/WellheadDynamics.WellStrap.Tenancy.Tests/DemoData/DemoDataAppServiceTests.cs`

**Interfaces:**
- Consumes: `WellManager`, `CompletionManager`, list and setup entities.
- Produces:
  - `DemoDataPlanBuilder.Build(DateOnly today)` returns a `DemoDataPlan`: plain records (operator, leases, batteries, list entries, wells with wellbores, completions and dated assignments) with no ids and no database access. Uses `new Random(20261207)` and nothing else random.
  - `DemoDataLoader.LoadAsync(DemoDataPlan plan)` writes the plan through the managers.
  - `IDemoDataAppService` (route `/api/app/demo-data`): `Task<DemoDataStatusDto> GetStatusAsync()` (`CanLoad` is true when the tenant has no well), `Task LoadAsync()`. Both need `WellStrap.DemoData`. `LoadAsync` throws `WellStrap:DemoData:TenantNotEmpty` if any well exists, and takes an ABP distributed lock named `DemoData:{tenantId}`; if the lock is held it throws `WellStrap:DemoData:AlreadyRunning`.
- Plan contents: operator "Caprock Ridge Energy"; 40 leases; 12 batteries; 300 wells in TX, NM, WY and OK; about 70% Active, 12% Plugged and abandoned, 8% Shut-in, 6% Temporarily abandoned, 4% Sold; about 70% oil, 13% water injection, 11% gas, the rest disposal and supply; rod pump on most producing oil wells; coordinates on about half the wells; depth reference on about one in seven; API numbers `SS CCC 9NNNN` with the real state code and a real county code for that state, sequence digits starting with 9; every well's comments begin "Demo data."; 8 fields, 3 area offices, 3 superintendents, 6 foremen, 4 engineers, 14 routes, 5 well groups, all with invented names.
- Named cases, each findable by a fixed well number on lease "Mesa Verde Unit": `1` two completions; `2H` sidetrack (two wellbores); `3` six status changes; `4` oil converted to water injection; `5` moved battery; `6` plugged; `7` no API number; `8` no coordinates.

- [ ] **Step 1: Write the failing tests:**

```csharp
// DemoDataPlanBuilderTests
[Fact] public void Two_builds_are_identical()                    // serialize both to JSON and compare
[Fact] public void Plan_has_40_leases_12_batteries_300_wells()
[Fact] public void Every_named_case_is_present()                 // one assertion per case above
[Fact] public void Every_api_number_is_10_digits_unique_and_has_9_as_its_sixth_digit()
[Fact] public void No_effective_date_is_after_today_and_none_repeats_within_a_completion()
[Fact] public void Status_mix_is_within_3_points_of_the_targets()
[Fact] public void Every_well_comment_starts_with_Demo_data()

// DemoDataAppServiceTests
[Fact] public async Task Load_fills_an_empty_tenant_and_the_well_list_shows_300()
[Fact] public async Task Load_is_refused_when_the_tenant_has_a_well()
[Fact] public async Task Second_load_while_the_first_runs_is_refused_and_leaves_300_wells()   // Review Focus 5
[Fact] public async Task Load_into_a_dedicated_tenant_writes_only_to_its_database()
[Fact] public async Task Load_without_the_permission_is_refused()
```

- [ ] **Step 2: Run** `dotnet test --filter DemoData`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: PASS, all projects.
- [ ] **Step 5: Commit** `feat: add the demo data generator`.

---

### Task 8: React setup screens

**Files:**
- Create: `react/src/lib/terms.ts`
- Create: `react/src/features/setup/{api.ts,OperatorsPage.tsx,OperatorDialog.tsx,LeasesPage.tsx,LeaseDialog.tsx,BatteriesPage.tsx,BatteryDialog.tsx,ListsPage.tsx,ListEntryDialog.tsx}` with a `.test.tsx` beside each page
- Modify: `react/src/routes/router.tsx`, `react/src/components/layout/AppLayout.tsx`

**Interfaces:**
- Consumes: the HTTP routes ABP derives from Tasks 1 and 2. Confirm each path on the host's Swagger page before writing `api.ts`, and list them in a comment at the top of the file as `features/users/api.ts` does.
- Produces:
  - `terms = { completion: 'Completion', completions: 'Completions' }`
  - Hooks in `setup/api.ts`: `useOperators()`, `useLeases(operatorId?)`, `useBatteries()`, `useListItems(kind, includeInactive)`, `useStatuses(includeInactive)`, `useClasses(includeInactive)`, `useLiftTypes(includeInactive)`, and `useSave...` / `useDelete...` mutations for each. TypeScript types mirror the DTOs.
  - Routes `/setup/operators`, `/setup/leases`, `/setup/batteries`, `/setup/lists`. A "Setup" navigation group shown when `WellStrap.Setup` is granted.
  - `errorText(error: unknown): string` in `react/src/lib/api/errors.ts`, mapping each `WellStrap:` code used in Tasks 1 to 7 to a plain sentence, falling back to the server's message.

- [ ] **Step 1: Write the failing tests** (msw handlers per test, `renderWithProviders` from `src/test/render.tsx`):

```tsx
// OperatorsPage.test.tsx
it('lists operators and adds one through the dialog')
it('shows the duplicate-name message from the server beside the name field')
it('explains why an operator with leases cannot be deleted')
// LeasesPage.test.tsx
it('filters leases by operator')
it('shows each lease with its well count')
// BatteriesPage.test.tsx
it('adds a battery and marks one inactive')
// ListsPage.test.tsx
it('switches between the ten lists')
it('shows the flag columns only for statuses and classes')
it('hides inactive entries until "Show inactive" is ticked')
// AppLayout.test.tsx (extend)
it('hides Setup without the WellStrap.Setup permission')
```

- [ ] **Step 2: Run** `npm test -- setup AppLayout`. Expected: FAIL (modules missing).
- [ ] **Step 3: Implement**, reusing `components/ui/*` and the `UsersPage` / `UserDialog` layout.
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS; no type errors.
- [ ] **Step 5: Commit** `feat: add setup screens for operators, leases, batteries and lists`.

---

### Task 9: React well list

**Files:**
- Create: `react/src/features/wells/{api.ts,WellsPage.tsx,WellFilters.tsx,StatusBadge.tsx}`, `WellsPage.test.tsx`
- Modify: `router.tsx`, `AppLayout.tsx`

**Interfaces:**
- Consumes: `GET /api/app/wells` (Task 6); list hooks from `setup/api.ts`.
- Produces:
  - `useWells(query: WellQuery)` with `keepPreviousData`; `WellQuery` mirrors `WellListInput`.
  - Route `/wells` whose search parameters hold the whole query (`filter`, the seven filter ids, `sort`, `page`), so a filtered list can be bookmarked and survives the back button. A "Wells" navigation item shown when `WellStrap.Wells` is granted.
  - `StatusBadge({ code, name })`.

- [ ] **Step 1: Write the failing tests:**

```tsx
it('shows lease and well number, operator, API, county, status, lift, battery, route and foreman')
it('formats a 10-digit API number as 42-501-12345')
it('shows "+1" beside the status of a well with two completions')
it('waits 300 ms after typing before it asks the server')
it('sends each chosen filter and returns to page 1')
it('asks for the next page and keeps the old rows visible while it loads')
it('sorts by a column when its heading is clicked, and reverses on the second click')
it('restores filters, sort and page from the address')
it('says "No wells match" with a clear-filters button when the result is empty')
it('offers "Add well" only with the WellStrap.Wells.Edit permission')
```

- [ ] **Step 2: Run** `npm test -- WellsPage`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the well list`.

---

### Task 10: React new well, well overview and dialogs

**Files:**
- Create: `react/src/features/wells/{NewWellPage.tsx,WellOverviewPage.tsx,IdentificationDialog.tsx,WellboreDialog.tsx,CompletionDialog.tsx,AssignmentDialog.tsx,AssignmentFields.tsx,HistoryTable.tsx,DeleteWellDialog.tsx}` with tests beside `NewWellPage`, `WellOverviewPage` and `AssignmentDialog`
- Modify: `react/src/features/wells/api.ts`, `router.tsx`

**Interfaces:**
- Consumes: `IWellsAppService` routes (Task 5); list hooks; `terms`; `errorText`.
- Produces: routes `/wells/new` and `/wells/$wellId`; hooks `useWell(id)`, `useCreateWell()`, `useUpdateWell()`, `useDeleteWell()`, `useSaveWellbore()`, `useSaveCompletion()`, `useRecordChange()`, `useCorrectAssignment()`, `useDeleteAssignment()`. `AssignmentDialog` takes `mode: 'record' | 'correct'`; its titles are "Record a change" and "Correct this entry".

- [ ] **Step 1: Write the failing tests:**

```tsx
// NewWellPage.test.tsx
it('requires lease, well number, status and effective date')
it('accepts an API number with dashes and shows the server\'s duplicate message beside that field')
it('defaults the effective date to today and refuses a later one')
it('offers only active list entries')
it('opens the new well\'s overview after saving')
// WellOverviewPage.test.tsx
it('heads the page with lease, well number, API number and current status')
it('shows each wellbore with its completions, and history newest first')
it('uses the word from terms.completion in headings and buttons')
it('shows an inactive foreman on the record, marked "(inactive)"')
it('hides the edit and delete actions without their permissions')
it('asks for the well\'s name to be typed before deleting it')
it('shows "Well not found" for an unknown id')
// AssignmentDialog.test.tsx
it('record mode starts from the current values with today\'s date')
it('correct mode starts from the chosen entry and keeps its date')
it('shows the duplicate-date message from the server beside the date')
it('keeps an inactive entry selectable when correcting the entry that already uses it')
```

- [ ] **Step 2: Run** `npm test -- NewWellPage WellOverviewPage AssignmentDialog`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the new-well form and the well overview`.

---

### Task 11: Demo data screen and owner's guide

**Files:**
- Create: `react/src/features/demo-data/{api.ts,DemoDataPage.tsx,DemoDataPage.test.tsx}`
- Modify: `router.tsx`, `AppLayout.tsx`, `docs/operations/first-run.md`

**Interfaces:**
- Consumes: `/api/app/demo-data` (Task 7).
- Produces: route `/setup/demo-data`, shown when `WellStrap.DemoData` is granted.

- [ ] **Step 1: Write the failing tests:**

```tsx
it('offers "Load demo data" when the tenant has no wells')
it('explains that demo data cannot be added once the tenant has wells, and shows no button')
it('disables the button and shows progress while loading')
it('links to the well list when loading finishes')
it('is absent from the navigation without the WellStrap.DemoData permission')
```

- [ ] **Step 2: Run** `npm test -- DemoDataPage`. Expected: FAIL.
- [ ] **Step 3: Implement.** Add to `first-run.md`, after the existing steps: run the DbMigrator again (it applies `AddWells` to the central database and every dedicated tenant, and seeds the default lists and permissions), rebuild the React app, sign in to `shared1`, open Setup, load demo data, open Wells, open well `Mesa Verde Unit # 2H`; then the same for `ded1`.
- [ ] **Step 4: Run** `npm test`, `npm run typecheck`, `npm run build`, and `dotnet test`. Expected: all PASS; the build writes to the host's `wwwroot/app`.
- [ ] **Step 5: Commit** `feat: add the demo data screen and extend the first-run guide`.
