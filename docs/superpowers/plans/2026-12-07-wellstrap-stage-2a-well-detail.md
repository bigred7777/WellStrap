# WellStrap Stage 2A: Well Detail Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A tenant can record each well's strings and their components, hole sections, cement, perforations, plugs and junk, formation tops and fluid levels, with dates and depths sufficient to reconstruct the wellbore on any date.

**Architecture:** New tenant-side entities beside the stage 1B ones, one migration, a `WellDetailAppService` under `/api/app/well-detail`, and a tabbed well page in React. Component depths are computed from the string's top depth and the lengths above; nothing stores them. Depth and size problems are reported as warnings by a pure domain service and never block a save.

**Tech Stack:** As stage 1B: ABP 11.0.0, .NET 11, EF Core, SQL Server (SQLite in tests), xUnit, Shouldly; React 19, TypeScript, TanStack Router and Query, Tailwind v4, Vitest, Testing Library, msw 3; npm.

**Spec:** `docs/superpowers/specs/2026-12-07-wellstrap-stage-2a-well-detail-design.md` (refines `docs/superpowers/specs/2026-12-07-wellstrap-design.md`; builds on the stage 1B design).

## Global Constraints

- Every new entity implements `IMultiTenant`, has a `Guid` key, and its table name starts with `Ws`.
- Strings are full-audited (soft delete) aggregate roots; their components are child entities. Hole sections, cement jobs, perforations, plugs, formation tops and fluid levels are audited aggregate roots with hard delete. Lists are audited with hard delete, as in 1B.
- Depths are measured depths in feet, `decimal(9,2)`, 0 to 60,000. Diameters are inches, `decimal(7,3)`, above 0 and at most 60. Weights are lb/ft, `decimal(7,2)`.
- No date is in the future ("today" from ABP's `IClock`). An end date (pulled, closed, removed) is on or after its start date.
- A component's depth is never stored and never accepted from a client.
- A rule violation throws `BusinessException` with a code `WellStrap:<Area>:<Rule>` added to `WellStrapDomainErrorCodes` and to `en.json` with a plain sentence. Warnings (Task 6) never throw.
- A list entry in use can be made inactive but not deleted (`WellStrap:Lists:InUse`). Inactive entries are refused for new records and kept on records that already use them, as in 1B.
- Permissions are the 1B ones: read `WellStrap.Wells`; create and change `WellStrap.Wells.Edit`; delete `WellStrap.Wells.Delete`; lists `WellStrap.Setup`.
- Every API address the React app calls is added to `ApiRoutesTests`.
- Nothing from the research data enters the repository, and its former name is never written. Refer to it as "research data".
- Front end uses npm from `react/`. .NET tests: `dotnet test` from the root.
- Do not push; the owner says when.

## Review Focus

1. **Pulling and re-running on the same day:** a string pulled on 2026-05-10 and a new one run on 2026-05-10 is the normal case and must be allowed; two strings both in the hole on 2026-05-11 must not. Tests in Task 2.
2. **Reordering or deleting a component mid-string:** sequences stay 1..n with no gaps or duplicates, and depths below move. Tests in Task 2.
3. **Changing a string's type to another kind after components exist:** refused, because the components would no longer belong. Test in Task 2.
4. **Deleting a completion or wellbore (1B actions) that has 2A records:** the records go with it and no orphan blocks later list deletions. Tests in Task 5.
5. **A well with no downhole records at all:** every tab says so plainly and offers the first action; the detail response is empty lists, not an error. Tests in Tasks 5, 9 and 10.

---

### Task 1: New lists

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Wells/StringKind.cs`
- Create: `src/WellheadDynamics.WellStrap.Domain/Lists/{StringType,ComponentType,PlugType,CementTopMethod}.cs`
- Modify: `ListKind.cs` (add `Formation = 8`), `DefaultListsDataSeedContributor.cs`, `IListsAppService.cs`, `ListDtos.cs`, `ListsAppService.cs`, `IListUsageChecker.cs`, `WellStrapDbContext.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Lists/DetailListsTests.cs`

**Interfaces:**
- Produces:
  - `enum StringKind { Casing = 1, Liner = 2, Tubing = 3, Rods = 4 }`
  - `StringType` (`Code` max 8 unique, `Name`, `Kind`, `IsActive`, `SortOrder`), table `WsStringTypes`. Defaults: `COND` Conductor casing, `SURF` Surface casing, `INT` Intermediate casing, `PROD` Production casing (all Casing); `LINER` Production liner (Liner); `TBG` Tubing (Tubing); `RODS` Rods (Rods).
  - `ComponentType` (`Name` unique within `Kind`, `Kind` (Casing, Tubing or Rods only), `IsMainPipe`, `IsActive`, `SortOrder`), table `WsComponentTypes`. Defaults, first of each kind is main pipe: Casing: Casing, Float collar, Float shoe, Guide shoe, Stage tool, Liner hanger, Crossover, Casing patch, Other. Tubing: Tubing, Seating nipple, Tubing anchor, Packer, Mud anchor, Perforated nipple, Bull plug, On-off tool, Crossover, Pump barrel, ESP pump, ESP motor, ESP seal, ESP gas separator, Gas lift valve, Other. Rods: Rods, Pony rods, Polished rod, Polished rod liner, Sinker bars, Insert pump, Plunger, Rod guide, Shear tool, On-off tool, Other.
  - `PlugType` (`Name` unique, `IsActive`, `SortOrder`), table `WsPlugTypes`. Defaults: Cement plug, Cast iron bridge plug, Retrievable bridge plug, Cement retainer, Packer, Fish, Junk, Fill, Sand, Other.
  - `CementTopMethod` (`Name` unique, `IsActive`, `SortOrder`), table `WsCementTopMethods`. Defaults: Circulated, Calculated, Cement bond log, Temperature survey, Estimated.
  - `IListsAppService` gains `Get…Async(bool includeInactive)`, `Create…Async`, `Update…Async(Guid id, …)`, `Delete…Async(Guid id)` for `StringTypes`/`StringType`, `ComponentTypes`/`ComponentType` (get also takes `StringKind? kind`), `PlugTypes`/`PlugType`, `CementTopMethods`/`CementTopMethod`. Routes follow the 1B pattern (`/api/app/lists/string-types`, `/api/app/lists/string-type`, `/api/app/lists/{id}/string-type`, and so on).
  - `IListUsageChecker` gains `IsStringTypeInUseAsync`, `IsComponentTypeInUseAsync`, `IsPlugTypeInUseAsync`, `IsCementTopMethodInUseAsync` (returning false until Tasks 2 to 4 implement them) and handles `ListKind.Formation`.
  - Codes: `WellStrap:Lists:KindNotAllowed` (a component type of kind Liner), `WellStrap:Lists:KindInUse` (changing the kind of a string or component type that is in use).

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public async Task New_tenant_starts_with_the_default_string_component_plug_and_cement_lists()
// 7 string types with the codes above; component types: 9 casing, 16 tubing, 11 rods, exactly one main pipe per kind;
// 10 plug types; 5 cement-top methods
[Fact] public async Task Seeding_twice_does_not_duplicate_them()
[Fact] public async Task Component_type_names_repeat_across_kinds_but_not_within_one()   // "Crossover" casing + tubing
[Fact] public async Task Component_type_of_kind_liner_is_refused()                       // WellStrap:Lists:KindNotAllowed
[Fact] public async Task Component_types_can_be_read_for_one_kind()
[Fact] public async Task Formation_is_a_name_only_list()                                  // ListKind.Formation round-trips
[Fact] public async Task These_lists_are_separate_per_tenant()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter DetailLists`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.** Seeding adds a default only when its code (string types) or kind + name (the others) is absent.
- [ ] **Step 4: Run** the same command. Expected: PASS, 7 tests.
- [ ] **Step 5: Commit** `feat: add string, component, plug and cement-top lists`.

---

### Task 2: Strings and components

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/Detail/{TubularString,StringComponent,ComponentValues,ComponentDepth,StringManager}.cs`
- Modify: `WellStrapDbContext.cs`, `WellStrapEntityFrameworkCoreModule.cs` (load components with a string), `WellStrapDomainErrorCodes.cs`, usage checker
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/TubularStringTests.cs`, `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/StringManagerTests.cs`

**Interfaces:**
- Produces:
  - `record ComponentValues(Guid ComponentTypeId, int Quantity, decimal Length, decimal? OutsideDiameter = null, decimal? InsideDiameter = null, decimal? Weight = null, string? Grade = null, string? Connection = null, string? Coating = null, string? Manufacturer = null, string? Model = null, string? SerialNumber = null, string? Comments = null)`
  - `record ComponentDepth(Guid ComponentId, decimal Top, decimal Bottom)`
  - `TubularString` (table `WsStrings`): `WellId`, `WellboreId`, `CompletionId?`, `StringTypeId`, `Kind` (copied from the type when set), `RunDate`, `PulledDate?`, `TopDepth`, `Comments`, `IReadOnlyCollection<StringComponent> Components`. Methods: `StringComponent AddComponent(Guid id, ComponentValues values, int? atSequence = null)`, `ChangeComponent(Guid componentId, ComponentValues values)`, `MoveComponent(Guid componentId, int toSequence)`, `RemoveComponent(Guid componentId)`, `IReadOnlyList<ComponentDepth> ComputeDepths()`, `decimal? BottomDepth` (null with no components), `bool IsInHoleOn(DateOnly date)`.
  - `StringComponent` (table `WsStringComponents`): `StringId`, `Sequence`, and the `ComponentValues` fields. Unique (`StringId`, `Sequence`).
  - `StringManager`: `Task<TubularString> RunAsync(Well well, Guid wellboreId, Guid? completionId, Guid stringTypeId, DateOnly runDate, decimal topDepth, Guid? copyComponentsFromStringId = null)`, `Task ChangeAsync(TubularString s, Guid stringTypeId, DateOnly runDate, DateOnly? pulledDate, decimal topDepth)`, `Task PullAsync(TubularString s, DateOnly pulledDate)`, `Task<StringComponent> AddComponentAsync(TubularString s, ComponentValues values, int? atSequence)`, `Task ChangeComponentAsync(TubularString s, Guid componentId, ComponentValues values)`.
  - "In the hole on date d": `RunDate <= d && (PulledDate == null || PulledDate > d)`. Two strings of the same type on the same owner overlap when both are in the hole on some date; a pull date equal to the next run date is not an overlap.
  - Codes: `WellStrap:Strings:CompletionRequired` (tubing or rods without a completion), `CompletionNotAllowed` (casing or liner with one), `CompletionNotInWellbore`, `OverlapsAnotherString`, `PulledBeforeRun`, `FutureDate`, `KindMismatch` (component type kind against string kind; a Liner string takes Casing component types), `KindChangeWithComponents`, `InsideDiameterNotSmaller`, `InvalidQuantity`, `InvalidLength`, `InvalidDepth`, `InvalidDiameter`, `UnknownReference`, `InactiveReference`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// TubularStringTests
[Fact] public void Depths_run_from_the_top_depth_through_the_lengths()
// TopDepth 0; lengths 4200.00, 1.50, 40.25 -> (0, 4200.00), (4200.00, 4201.50), (4201.50, 4241.75); BottomDepth 4241.75
[Fact] public void A_liner_starts_at_its_top_depth()                 // TopDepth 8100; length 2400 -> (8100, 10500)
[Fact] public void A_zero_length_component_has_equal_top_and_bottom()
[Fact] public void A_string_with_no_components_has_no_bottom_depth()
[Fact] public void Adding_at_a_sequence_pushes_the_rest_down()       // sequences stay 1..n
[Fact] public void Moving_a_component_renumbers_without_gaps_and_moves_depths()
[Fact] public void Removing_a_component_closes_the_gap()
[Fact] public void Inside_diameter_must_be_smaller_than_outside()
[Fact] public void Quantity_below_one_and_negative_length_are_refused()
[Theory] [InlineData("2026-05-09", false)] [InlineData("2026-05-10", true)] [InlineData("2026-08-01", true)]
         [InlineData("2026-09-14", true)] [InlineData("2026-09-15", false)]
public void In_the_hole_from_the_run_date_until_the_day_before_it_was_pulled(string date, bool expected)
// run 2026-05-10, pulled 2026-09-15

// StringManagerTests
[Fact] public async Task Tubing_needs_a_completion_and_casing_must_not_have_one()
[Fact] public async Task Completion_must_belong_to_the_wellbore()
[Fact] public async Task A_second_tubing_string_while_the_first_is_in_the_hole_is_refused()
[Fact] public async Task Pulling_and_rerunning_on_the_same_day_is_allowed()
[Fact] public async Task A_string_run_into_a_gap_between_two_others_may_not_overlap_either()
[Fact] public async Task Surface_and_production_casing_may_be_in_the_hole_together()     // different types
[Fact] public async Task Tubing_in_two_completions_of_one_wellbore_do_not_conflict()
[Fact] public async Task Rerunning_can_copy_the_previous_strings_components()            // same values, new ids, same order
[Fact] public async Task Casing_component_in_a_tubing_string_is_refused_and_in_a_liner_is_allowed()
[Fact] public async Task Changing_a_strings_type_to_another_kind_with_components_is_refused()
[Fact] public async Task Pulled_date_before_run_date_or_in_the_future_is_refused()
[Fact] public async Task String_type_and_component_type_in_use_cannot_be_deleted()
```

- [ ] **Step 2: Run** `dotnet test --filter "TubularString|StringManager"`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 26 test cases.
- [ ] **Step 5: Commit** `feat: add strings and components with computed depths`.

---

### Task 3: Hole sections and cement jobs

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/Detail/{HoleSection,CementJob,CementStage,CementStageKind,DownholeManager}.cs`
- Modify: `WellStrapDbContext.cs`, EF module (load stages with a job), error codes, usage checker
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/HoleAndCementTests.cs`

**Interfaces:**
- Produces:
  - `HoleSection` (table `WsHoleSections`): `WellId`, `WellboreId`, `Top`, `Bottom`, `Diameter`, `Comments`.
  - `CementJob` (table `WsCementJobs`): `WellId`, `WellboreId`, `StringId?`, `Top`, `Bottom`, `TopMethodId?`, `JobDate?`, `Comments`, `IReadOnlyCollection<CementStage> Stages`; `ReplaceStages(IEnumerable<CementStageValues>)`.
  - `CementStage` (table `WsCementStages`): `Sequence`, `Kind` (`enum CementStageKind { Lead = 1, Tail = 2 }`), `Sacks?` (int ≥ 0), `CementClass` (max 16), `SlurryWeight?` (ppg, 0 to 30), `Yield?` (cu ft/sack, 0 to 20), `Comments`.
  - `DownholeManager` (domain service, extended in Task 4): `Task<HoleSection> AddHoleSectionAsync(Well well, Guid wellboreId, decimal top, decimal bottom, decimal diameter)`, `Task ChangeHoleSectionAsync(HoleSection s, decimal top, decimal bottom, decimal diameter)`, `Task<CementJob> AddCementJobAsync(Well well, Guid wellboreId, Guid? stringId, decimal top, decimal bottom, Guid? topMethodId, DateOnly? jobDate)`, `Task ChangeCementJobAsync(CementJob j, …same…)`.
  - Codes: `WellStrap:Hole:BottomNotBelowTop`, `WellStrap:Hole:Overlap` (sections sharing only an end depth do not overlap), `WellStrap:Cement:BottomNotBelowTop`, `WellStrap:Cement:StringNotCasing` (the string must be Casing or Liner in the same wellbore), plus the shared `InvalidDepth`, `InvalidDiameter`, `FutureDate`, `UnknownReference`, `InactiveReference` under `WellStrap:Detail:`.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public async Task Hole_section_bottom_must_be_below_its_top()
[Fact] public async Task Overlapping_hole_sections_are_refused_but_adjoining_ones_are_fine()   // 0-450 and 450-4200 fine; 400-900 refused
[Fact] public async Task Hole_sections_of_two_wellbores_do_not_conflict()
[Fact] public async Task Cement_job_may_name_a_casing_string_of_the_same_wellbore_only()       // tubing refused; another wellbore's casing refused
[Fact] public async Task Cement_stages_are_kept_in_order_and_replaced_as_a_set()
[Fact] public async Task Cement_top_method_in_use_cannot_be_deleted()
[Fact] public async Task Depth_beyond_60000_and_diameter_above_60_are_refused()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter HoleAndCement`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 7 tests.
- [ ] **Step 5: Commit** `feat: add hole sections and cement jobs`.

---

### Task 4: Perforations, plugs, formation tops and fluid levels

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/Detail/{Perforation,Plug,FormationTop,FluidLevel,FluidLevelKind}.cs`
- Modify: `DownholeManager.cs`, `WellStrapDbContext.cs`, error codes, usage checker
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/DownholeRecordsTests.cs`

**Interfaces:**
- Produces:
  - `Perforation` (table `WsPerforations`): `WellId`, `WellboreId`, `CompletionId`, `Top`, `Bottom`, `OpenedDate?`, `ClosedDate?`, `IsOpenHole`, `ShotsPerFoot?` (0 to 99), `TotalShots?`, `HoleDiameter?`, `GunType` (max 32), `Name` (max 64), `Comments`; `bool IsOpenOn(DateOnly date)`: not closed, or closed after the date; and, when opened is known, opened on or before the date.
  - `Plug` (table `WsPlugs`): `WellId`, `WellboreId`, `PlugTypeId`, `Top`, `Bottom?`, `Diameter?`, `BlocksWellbore`, `SetDate?`, `RemovedDate?`, `Comments`; `bool IsInHoleOn(DateOnly date)`.
  - `FormationTop` (table `WsFormationTops`): `WellId`, `WellboreId`, `FormationId` (a `ListItem` of kind Formation), `Top`, `Bottom?`, `Comments`. Unique (`WellboreId`, `FormationId`).
  - `FluidLevel` (table `WsFluidLevels`): `WellId`, `CompletionId`, `Date`, `Depth`, `Kind` (`enum FluidLevelKind { Producing = 1, Static = 2 }`), `IsStable`, `Comments`. Unique (`CompletionId`, `Date`, `Kind`).
  - `DownholeManager` gains `Add…Async` / `Change…Async` pairs for the four, each taking the `Well`, the owner id and the fields above, and checking the owner belongs to the well.
  - Codes: `WellStrap:Perforations:BottomAboveTop`, `ClosedBeforeOpened`; `WellStrap:Plugs:BottomAboveTop`, `RemovedBeforeSet`; `WellStrap:Formations:Duplicate`, `BottomAboveTop`; `WellStrap:FluidLevels:Duplicate`.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public async Task Perforation_bottom_may_equal_its_top_but_not_be_above_it()
[Fact] public async Task Perforation_closed_before_it_was_opened_is_refused()
[Theory] [InlineData("2019-12-31", false)] [InlineData("2020-01-01", true)] [InlineData("2023-06-30", true)] [InlineData("2023-07-01", false)]
public async Task Perforation_is_open_from_its_opened_date_until_the_day_before_it_closed(string date, bool expected)
// opened 2020-01-01, closed 2023-07-01
[Fact] public async Task Perforation_with_no_dates_counts_as_open()
[Fact] public async Task Plug_removed_before_it_was_set_is_refused()
[Fact] public async Task Plug_type_must_be_an_active_entry_of_the_plug_list()
[Fact] public async Task One_formation_top_per_formation_per_wellbore()
[Fact] public async Task Foreman_given_as_a_formation_is_refused()                      // wrong list kind
[Fact] public async Task One_fluid_level_per_completion_date_and_kind()                 // producing + static on one day is fine
[Fact] public async Task Records_must_belong_to_the_well_they_are_added_through()       // another well's completion id refused
[Fact] public async Task Plug_type_and_formation_in_use_cannot_be_deleted()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter DownholeRecords`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same command. Expected: PASS, 14 test cases.
- [ ] **Step 5: Commit** `feat: add perforations, plugs, formation tops and fluid levels`.

---

### Task 5: Well detail service and migration

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Application.Contracts/Wells/Detail/{IWellDetailAppService,WellDetailDto,StringDtos,HoleAndCementDtos,DownholeDtos}.cs`
- Create: `src/WellheadDynamics.WellStrap.Application/Wells/Detail/WellDetailAppService*.cs`
- Modify: `WellsAppService.cs` (deleting a well, wellbore or completion removes its 2A records), `ApiRoutesTests.cs`
- Create: migration `AddWellDetail`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/{WellDetailAppServiceTests,WellDetailIsolationTests}.cs`

**Interfaces:**
- Produces `IWellDetailAppService` (route `/api/app/well-detail`). Every method takes the well as `Guid id` first, so routes read `/api/app/well-detail/{id}/…`. Every change returns the whole `WellDetailDto`.
  - `Task<WellDetailDto> GetAsync(Guid id, DateOnly? asOf = null)`: `AsOf` (today when not given), and per wellbore: `Strings`, `HoleSections`, `CementJobs`, `Plugs`, `FormationTops`; per completion: `Strings`, `Perforations`, `FluidLevels`. Each string carries `IsInHole` (on `AsOf`), `BottomDepth`, and components with computed `Top` and `Bottom`. Each perforation carries `IsOpen`; each plug `IsInHole`. All records are returned regardless of `AsOf`; the flags say what is in the hole on that date. References are `NamedRef` as in 1B.
  - Strings: `RunStringAsync(Guid id, RunStringDto)`, `UpdateStringAsync(Guid id, Guid stringId, UpdateStringDto)`, `PullStringAsync(Guid id, Guid stringId, PullStringDto)`, `DeleteStringAsync(Guid id, Guid stringId)`, `AddComponentAsync(Guid id, Guid stringId, SaveComponentDto)` (with optional `AtSequence`), `UpdateComponentAsync(Guid id, Guid stringId, Guid componentId, SaveComponentDto)`, `MoveComponentAsync(Guid id, Guid stringId, Guid componentId, MoveComponentDto)`, `DeleteComponentAsync(Guid id, Guid stringId, Guid componentId)`.
  - For each of hole section, cement job (with its stages in the same DTO), perforation, plug, formation top and fluid level: `Add…Async(Guid id, Save…Dto)`, `Update…Async(Guid id, Guid …Id, Save…Dto)`, `Delete…Async(Guid id, Guid …Id)`. The owner (wellbore or completion) is a field of the `Save…Dto`.
  - Deletes need `WellStrap.Wells.Delete`; other changes `WellStrap.Wells.Edit`.

- [ ] **Step 1: Write the failing tests:**

```csharp
// WellDetailAppServiceTests
[Fact] public async Task A_well_with_no_downhole_records_returns_empty_lists()
[Fact] public async Task Detail_groups_casing_under_the_wellbore_and_tubing_under_the_completion()
[Fact] public async Task Components_come_back_in_order_with_computed_depths()
[Fact] public async Task As_of_a_past_date_marks_which_strings_perforations_and_plugs_were_in_the_hole()
[Fact] public async Task Pull_then_run_with_copy_gives_a_new_string_with_the_same_components()
[Fact] public async Task Moving_a_component_changes_the_depths_in_the_answer()
[Fact] public async Task Cement_job_saves_and_returns_its_stages_in_order()
[Fact] public async Task Every_reference_is_named_and_marks_inactive_entries()
[Fact] public async Task Deleting_a_completion_removes_its_tubing_perforations_and_fluid_levels()
[Fact] public async Task Deleting_a_wellbore_removes_its_casing_hole_cement_plugs_and_formation_tops()
[Fact] public async Task Deleting_a_well_removes_all_of_it_and_frees_the_list_entries()   // plug type can then be deleted
[Fact] public async Task Changes_need_edit_and_deletes_need_delete()
[Fact] public async Task A_record_id_from_another_well_is_not_found()

// WellDetailIsolationTests
[Fact] public async Task Shared_tenant_cannot_read_or_change_another_tenants_well_detail()
[Fact] public async Task Dedicated_tenants_strings_are_stored_in_its_own_database()
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter WellDetail`. Expected: FAIL to compile.
- [ ] **Step 3: Implement.** Because 2A records are hard-deleted with their owner (strings soft-deleted), a deleted well's records stop counting as "in use"; delete the 1B assignment rows of a deleted completion as well (they are unreachable once it is deleted), so the rule is the same everywhere. This replaces the stage 1B behaviour in which such rows kept list entries in use.
- [ ] **Step 4: Add the migration** `dotnet ef migrations add AddWellDetail --project src/WellheadDynamics.WellStrap.EntityFrameworkCore --startup-project src/WellheadDynamics.WellStrap.DbMigrator`. Expected: creates the thirteen tables from Tasks 1 to 4 and changes no other table. Read it.
- [ ] **Step 5: Extend `ApiRoutesTests`** with every route above and the four list routes of Task 1, then run `dotnet test`. Expected: PASS, all projects.
- [ ] **Step 6: Commit** `feat: add the well detail service and migration`.

---

### Task 6: Warnings

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/Detail/{WellCheck,WellCheckKind,WellChecker}.cs`
- Modify: `WellDetailDto` (add `Warnings`), `WellDetailAppService`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/WellCheckerTests.cs`

**Interfaces:**
- Produces:
  - `enum WellCheckKind { DeeperThanTotalDepth = 1, LargerThanHole = 2, LargerThanOuterCasing = 3, PerforationOutsideCasing = 4, MainPipeWithoutDiameter = 5 }`
  - `record WellCheck(WellCheckKind Kind, string RecordType, Guid RecordId, Guid WellboreId, string Message)`; `RecordType` is one of `string`, `component`, `cementJob`, `perforation`, `plug`.
  - `WellChecker.Check(WellSnapshot snapshot, DateOnly asOf)`: a pure function over plain records (wellbores with total depth, strings with computed depths, hole sections, cement jobs, perforations, plugs). No database access. Only what is in the hole on `asOf` is checked.
  - `WellDetailDto.Warnings`: `List<WellWarningDto>` with `Kind`, `RecordType`, `RecordId`, `WellboreId`, `Message`, and `Tab` (`strings`, `hole`, `perforations` or `plugs`).
- Rules, each only when the numbers needed are present:
  - Deeper than total depth: a string's bottom, a cement job's bottom, a perforation's bottom, or a plug's top or bottom exceeds the wellbore's total depth.
  - Larger than hole: a casing or liner component's outside diameter exceeds the diameter of a hole section that covers any part of it.
  - Larger than outer casing: a casing or liner component's outside diameter is not smaller than the smallest inside diameter, over the same depths, of another casing or liner string in that wellbore whose type sorts before it.
  - Perforation outside casing: an open perforation that is not open hole lies partly or wholly outside every casing or liner string's top-to-bottom range.
  - Main pipe without diameter: a main-pipe component has no outside diameter.

- [ ] **Step 1: Write the failing tests** (one "triggers" and one "does not" per rule, plus):

```csharp
[Fact] public void A_well_with_no_records_has_no_warnings()
[Fact] public void A_pulled_string_is_not_checked()
[Fact] public void Missing_total_depth_or_missing_diameters_suppress_the_checks_that_need_them()
[Fact] public void A_liner_inside_production_casing_is_compared_over_the_overlap_only()
[Fact] public void Each_warning_names_its_record_and_reads_as_a_sentence()
// e.g. "Production casing reaches 9,150 ft, below the wellbore's total depth of 9,000 ft."
```

- [ ] **Step 2: Run** `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter WellChecker`. Expected: FAIL to compile.
- [ ] **Step 3: Implement**, and have `GetAsync` build the snapshot and include the warnings.
- [ ] **Step 4: Run** `dotnet test`. Expected: PASS, including one new assertion in `WellDetailAppServiceTests` that a deep string produces a warning with `Tab == "strings"`.
- [ ] **Step 5: Commit** `feat: add well detail warnings`.

---

### Task 7: Demo data for well detail

**Files:**
- Modify: `DemoDataPlan.cs`, `DemoDataPlanBuilder.cs`, `DemoDataLoader.cs`, `IDemoDataAppService.cs`, `DemoDataAppService.cs`
- Test: extend `DemoDataPlanBuilderTests.cs` and `DemoDataAppServiceTests.cs`

**Interfaces:**
- Produces:
  - `DemoWellbore` gains `HoleSections`, `Strings` (casing and liner), `CementJobs`, `Plugs`, `FormationTops`; `DemoCompletion` gains `Strings` (tubing and rods), `Perforations`, `FluidLevels`. All by name, no ids.
  - The detail is drawn from a second generator, `new Random(20261208)`, so the 1B part of the plan is byte-for-byte what it was. A test pins this by comparing the 1B part with a stored hash.
  - `DemoDataStatusDto` gains `CanAddDetail`: true when the tenant has wells whose comments start "Demo data." and none of them has a string or hole section.
  - `IDemoDataAppService.AddDetailAsync()` (route `POST /api/app/demo-data/add-detail`): adds the plan's detail to the tenant's demo wells, matched by lease name and well number; refuses with `WellStrap:DemoData:NoDemoWells` or `WellStrap:DemoData:DetailAlreadyLoaded`; same lock as `LoadAsync`. `LoadAsync` now loads wells and detail together.
- Mix: about 60% of wells complete, 20% partial (casing and hole only), 20% none. Named cases on "Mesa Verde Unit": `9` liner hung at depth; `10` tubing pulled and re-run three times; `11` closed perforations with open ones above; `12` bridge plug with cement on top; `13` components with no diameters; `14` ESP completion; `15` to `18` one warning kind each; `2H` casing in the original hole and a liner in the sidetrack.

- [ ] **Step 1: Write the failing tests:**

```csharp
[Fact] public void The_stage_1B_part_of_the_plan_is_unchanged()
[Fact] public void Two_builds_of_the_detail_are_identical()
[Fact] public void About_60_percent_complete_20_partial_20_none()                // each within 5 points
[Fact] public void Every_named_detail_case_is_present()
[Fact] public void Every_string_respects_the_rules()                             // no overlap, kinds match, dates ordered, none in the future
[Fact] public void Wells_15_to_18_each_trigger_exactly_their_warning()           // through WellChecker
[Fact] public async Task Load_fills_wells_and_detail_and_the_named_cases_read_back()
[Fact] public async Task Add_detail_completes_a_tenant_loaded_before_this_stage()   // load wells only via the 1B loader path, then add
[Fact] public async Task Add_detail_twice_is_refused()
[Fact] public async Task Add_detail_without_demo_wells_is_refused()
```

- [ ] **Step 2: Run** `dotnet test --filter DemoData`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `dotnet test`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: extend the demo data to well detail`.

---

### Task 8: React lists and API layer

**Files:**
- Modify: `react/src/features/setup/{api.ts,lists.ts,ListsPage.tsx,ListEntryDialog.tsx,testData.ts,ListsPage.test.tsx}`
- Create: `react/src/features/wells/detail/{api.ts,testData.ts}`

**Interfaces:**
- Produces:
  - `setup/api.ts`: `stringKinds`, `useStringTypes()`, `useComponentTypes(kind?)`, `usePlugTypes()`, `useCementTopMethods()`, `listKinds.formation = 8`, and their save and delete mutations.
  - The Lists screen offers fifteen lists. String types show Code and Kind; component types show Kind and Main pipe and can be filtered by kind.
  - `wells/detail/api.ts`: TypeScript types mirroring `WellDetailDto`; `useWellDetail(wellId, asOf?)`; one mutation hook per service method, each replacing the cached detail with the answer.

- [ ] **Step 1: Write the failing tests** (extend `ListsPage.test.tsx`):

```tsx
it('offers the five new lists')
it('shows kind for string types and kind and main pipe for component types')
it('filters component types by kind')
it('saves a component type with its kind and main-pipe flag')
```

- [ ] **Step 2: Run** `npm test -- ListsPage`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the well detail lists and API layer to the app`.

---

### Task 9: React well tabs and the Strings tab

**Files:**
- Create: `react/src/features/wells/WellLayout.tsx`, `react/src/features/wells/detail/{StringsTab.tsx,StringCard.tsx,RunStringDialog.tsx,PullStringDialog.tsx,ComponentDialog.tsx,WarningsBanner.tsx}` with tests beside `WellLayout`, `StringsTab` and `ComponentDialog`
- Modify: `router.tsx`, `WellOverviewPage.tsx` (its heading moves into `WellLayout`), `react/src/test/render.tsx`

**Interfaces:**
- Consumes: Task 8 hooks.
- Produces: routes `/wells/$wellId` (Overview), `/wells/$wellId/strings`, `/hole`, `/perforations`, `/plugs`, `/formations`, `/fluid-levels`; `WellLayout` renders the heading, the warnings banner, the tab row with a warning count per tab, and the tab.

- [ ] **Step 1: Write the failing tests:**

```tsx
// WellLayout.test.tsx
it('shows the seven tabs and marks the current one')
it('shows the warnings with a count on the tab each concerns')
it('shows no banner when there are no warnings')
// StringsTab.test.tsx
it('says no strings are recorded and offers "Run a string"')
it('groups casing under its wellbore and tubing and rods under their completion')
it('lists components top to bottom with top and bottom depths')
it('hides pulled strings until "Show pulled strings" is ticked')
it('offers casing types for a wellbore and tubing and rod types for a completion')
it('offers to copy the components of the string just pulled')
it('pulls a string with a date no later than today')
it('shows the overlap refusal from the server in the dialog')
it('moves a component up and down and sends its new position')
it('hides every action without the edit permission')
// ComponentDialog.test.tsx
it('offers only component types of the string\'s kind')
it('requires type, quantity and length, and leaves diameters optional')
it('shows the inside-diameter refusal beside that field')
```

- [ ] **Step 2: Run** `npm test -- WellLayout StringsTab ComponentDialog`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the well tabs and the strings tab`.

---

### Task 10: React remaining tabs

**Files:**
- Create: `react/src/features/wells/detail/{HoleCementTab,PerforationsTab,PlugsTab,FormationsTab,FluidLevelsTab}.tsx`, their dialogs, and a test beside each tab

- [ ] **Step 1: Write the failing tests:**

```tsx
// each tab
it('says nothing is recorded yet and offers the first action')
it('lists its records with depths in feet')
it('adds, edits and deletes through its dialog')
it('hides actions without the edit permission')
// HoleCementTab
it('shows a cement job with its stages and the string it cemented')
it('shows the overlap refusal for a hole section beside the depths')
// PerforationsTab
it('shows open and closed perforations apart, per completion')
// PlugsTab
it('shows plugs in the hole first and removed ones on request')
// FluidLevelsTab
it('lists levels newest first per completion')
```

- [ ] **Step 2: Run** `npm test -- Tab`. Expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the hole, cement, perforation, plug, formation and fluid level tabs`.

---

### Task 11: Demo detail button and owner's guide

**Files:**
- Modify: `react/src/features/demo-data/{api.ts,DemoDataPage.tsx,DemoDataPage.test.tsx}`, `docs/operations/first-run.md`

- [ ] **Step 1: Write the failing tests:**

```tsx
it('offers "Add demo well detail" when the tenant has demo wells without it')
it('offers nothing more once the detail is loaded')
it('shows progress and then links to a well\'s strings tab')
```

- [ ] **Step 2: Run** `npm test -- DemoDataPage`. Expected: FAIL.
- [ ] **Step 3: Implement.** Add step 10 to `first-run.md`: run the DbMigrator, rebuild the app, in `shared1` choose **Add demo well detail**, open "Mesa Verde Unit # 9" and check the liner's top depth on the Strings tab, open "# 10" and tick "Show pulled strings", open "# 15" and read its warning; repeat the first two on `ded1`.
- [ ] **Step 4: Run** `npm test`, `npm run typecheck`, `npm run build` and `dotnet test`. Expected: all PASS.
- [ ] **Step 5: Commit** `feat: add the demo detail button and extend the first-run guide`.
