# WellStrap Stage 2B: Wellbore Schematic Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Draw each wellbore from its stage 2A records, for today or any past date, on a new Schematic tab that can be printed and downloaded.

**Architecture:** The server adds two small things (a "drawn as" symbol on component and plug types, and "sidetracked from" on a wellbore) and returns them through the existing detail read. The React app turns a `WellDetail` into a `SchematicLayout` with a pure function, and an SVG component paints the layout. Every drawing rule lives in the layout function and is tested as data.

**Tech Stack:** ABP 11 / .NET 11 / EF Core; React 19, TypeScript, TanStack Router and Query, Tailwind v4, Vitest, Testing Library, msw. No new packages.

**Spec:** `docs/superpowers/specs/2026-12-08-wellstrap-stage-2b-schematic-design.md`

## Global Constraints

- Nothing from the research data enters the repository; refer to it only as "research data".
- Commits as Jeffrey Grizzle with the session trailers. No push or pull request without the owner's say-so.
- Depths are measured depths in feet as entered; the kelly-bushing height is shown, never added or subtracted.
- Records with a stage 2A warning are drawn as recorded and flagged. Nothing is clipped or corrected.
- Anything drawn with an assumed size is marked `assumed` in the layout and dashed on screen.
- The Schematic tab changes no data and needs only `WellStrap.Wells`.
- Business refusals use `WellStrap:<Area>:<Rule>` codes with an `en.json` sentence.
- Every route the React app calls is pinned in `ApiRoutesTests`.
- The stage 1B wells plan changes only by 2H's sidetrack parent (Task 2 proves it against the old hash).
- User-facing text: plain words, depths with thousands separators and "ft".

## Review Focus

- A well with no records of one kind (no hole sections, no total depth, no diameters at all) must still draw, with no `NaN` in any coordinate. Test: Task 4 `never produces a coordinate that is not a finite number`.
- A zoom range that is empty, reversed or outside the well must fall back to Fit. Test: Task 3 `falls back to the full range for an empty or reversed window`.
- Two labels at the same depth must not overlap, and must stay in depth order. Test: Task 5 `spreads labels that would overlap and keeps their order`.
- A sidetrack whose parent chain loops (bad data) must not hang the page. Tests: Task 2 refuses the loop on save; Task 5 `stops following parents after the first repeat`.
- An "as of" date before anything was run must show the empty state, not a blank drawing. Test: Task 6 `says nothing was in the hole on that date`.

---

### Task 1: "Drawn as" on component types and plug types

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain.Shared/Wells/SchematicSymbols.cs`
- Modify: `Domain/Lists/{ComponentType,PlugType,DefaultListsDataSeedContributor}.cs`, `Application.Contracts/Lists/*` (the component-type and plug-type DTOs), `Application/Lists/ListsAppService.Detail.cs`, `Application.Contracts/Wells/Detail/WellDetailDtos.cs`, `Application/Wells/Detail/WellDetailAppService.Build.cs`, `EntityFrameworkCore/WellStrapDbContext.cs`
- Test: `test/...Tenancy.Tests/Lists/DetailListsTests.cs`, `test/...Tenancy.Tests/Wells/WellDetailAppServiceTests.cs`

**Interfaces:**
- Produces:
  - `enum ComponentSymbol { Generic = 0, Pipe = 1, Collar = 2, Shoe = 3, Hanger = 4, Packer = 5, Anchor = 6, Nipple = 7, Pump = 8, EspPump = 9, EspMotor = 10, GasSeparator = 11, SinkerBar = 12, PolishedRod = 13, Crossover = 14 }`
  - `enum PlugSymbol { Generic = 0, CementPlug = 1, BridgePlug = 2, Retainer = 3, Packer = 4, Fish = 5, Fill = 6 }`
  - `ComponentType.Symbol`, `PlugType.Symbol` (settable, default `Generic`).
  - `ComponentTypeDto.Symbol`, `SaveComponentTypeDto.Symbol`; new `PlugTypeDto : SimpleEntryDto { PlugSymbol Symbol }` and `SavePlugTypeDto`, replacing the simple DTOs on the plug-type methods.
  - `StringComponentDto.Symbol` (`ComponentSymbol`), `PlugDto.Symbol` (`PlugSymbol`).
  - `DefaultListsDataSeedContributor.DefaultComponentSymbols : IReadOnlyDictionary<(StringKind, string), ComponentSymbol>` and `DefaultPlugSymbols : IReadOnlyDictionary<string, PlugSymbol>`.

- [ ] **Step 1: Write the failing tests**

```csharp
// DetailListsTests
A_new_tenant_gets_symbols_on_its_default_component_and_plug_types()   // Casing->Pipe, Float shoe->Shoe, Liner hanger->Hanger, Packer->Packer, Tubing anchor->Anchor, Seating nipple->Nipple, Insert pump->Pump, ESP pump->EspPump, ESP motor->EspMotor, ESP gas separator->GasSeparator, Sinker bars->SinkerBar, Polished rod->PolishedRod, Crossover->Crossover, Other->Generic; Cement plug->CementPlug, Cast iron bridge plug->BridgePlug, Retrievable bridge plug->BridgePlug, Cement retainer->Retainer, Packer->Packer, Fish->Fish, Junk->Fish, Fill->Fill, Sand->Fill
Seeding_again_sets_symbols_only_where_the_entry_is_still_generic_and_default_named()  // set Packer to Generic -> reseeded to Packer; set "Float shoe" to Collar -> stays Collar; rename "Fish" -> untouched
A_component_type_and_a_plug_type_save_and_return_their_symbol()
// WellDetailAppServiceTests
The_detail_returns_each_component_and_plug_symbol()
```

- [ ] **Step 2: Run** `dotnet test --filter "DetailLists|WellDetailAppService"`. Expected: FAIL (members missing).
- [ ] **Step 3: Implement.** Map both columns as required ints with default 0. Do not add the migration yet (Task 2 adds one for both changes).
- [ ] **Step 4: Run the same filter.** Expected: PASS.
- [ ] **Step 5: Commit** `feat: add schematic symbols to component and plug types`.

### Task 2: "Sidetracked from" on a wellbore, detail fields, migration

**Files:**
- Modify: `Domain/Wells/{Wellbore,Well,WellManager}.cs`, `Domain.Shared/WellStrapDomainErrorCodes.cs`, `Localization/WellStrap/en.json`, `Application.Contracts/Wells/WellDtos.cs`, `Application/Wells/WellsAppService.cs`, `Application.Contracts/Wells/Detail/WellDetailDtos.cs`, `Application/Wells/Detail/WellDetailAppService.Build.cs`, `Domain/DemoData/{DemoDataPlan,DemoDataPlanBuilder,DemoDataLoader}.cs`, `EntityFrameworkCore/WellStrapDbContext.cs`
- Create: migration `AddSchematic`
- Test: `test/...Domain.Tests/Wells/WellTests.cs`, `test/...Tenancy.Tests/Wells/WellsAppServiceTests.cs`, `WellDetailAppServiceTests.cs`, `DemoData/*`, `test/...Domain.Tests/DemoData/DemoDetailPlanBuilderTests.cs` (hash)

**Interfaces:**
- Produces:
  - `Wellbore.ParentWellboreId : Guid?` (private set); `Well.SetWellboreParent(Guid wellboreId, Guid? parentWellboreId)`.
  - Codes `WellStrap:Wellbores:ParentNotInThisWell`, `WellStrap:Wellbores:ParentIsItself`, `WellStrap:Wellbores:ParentLoop`, `WellStrap:Wellbores:HasSidetracks`.
  - `SaveWellboreDto.ParentWellboreId : Guid?` (so `WellboreDto` carries it).
  - `WellboreDetailDto` gains `PlugBackDepth`, `KickOffPoint`, `ParentWellboreId`, `KellyBushingHeight`, `DepthReference`.
  - `DemoWellbore` gains `int? ParentNumber` (last, optional); 2H's sidetrack has `ParentNumber = 1`.

- [ ] **Step 1: Write the failing tests**

```csharp
// WellTests
A_wellbore_can_name_another_wellbore_of_the_same_well_as_its_parent()
A_wellbore_cannot_be_its_own_parent()                       // ParentIsItself
A_parent_from_another_well_is_refused()                     // ParentNotInThisWell
A_parent_chain_that_loops_is_refused()                      // 1->2 then 2->1: ParentLoop
Removing_a_wellbore_that_others_are_sidetracked_from_is_refused()   // HasSidetracks
// WellsAppServiceTests
Saving_a_wellbore_sets_and_clears_its_parent()
// WellDetailAppServiceTests
The_detail_returns_plug_back_depth_kick_off_point_parent_and_depth_reference()
// DemoData
The_sidetrack_on_Mesa_Verde_2H_names_the_original_hole()     // after LoadAsync
```

- [ ] **Step 2: Run** `dotnet test --filter "WellTests|WellsAppService|WellDetailAppService|DemoData"`. Expected: FAIL.
- [ ] **Step 3: Implement.** Foreign key `ParentWellboreId -> WsWellbores(Id)` with `DeleteBehavior.Restrict`. `ReadWellsAsync` fills `ParentNumber`. Add the migration: `dotnet ef migrations add AddSchematic` from the EntityFrameworkCore project; it must add exactly three columns, one index and one foreign key.
- [ ] **Step 4: Update the pinned wells-plan hash.** The new member changes the serialised plan for every wellbore, so replace the hash in `The_wells_plan_is_unchanged_by_this_stage` with the new value, rename the test `The_wells_plan_changes_only_by_the_sidetrack_parent`, and assert in it that exactly one wellbore in the plan has a `ParentNumber` (2H's second, value 1) and that serialising the plan with that one nulled and the `"ParentNumber":null` members removed still hashes to `3C3D2A4E3A39A557EBC9B3696A23B9256BEFAE7AD1E88E6CF930B52C2B342930`.
- [ ] **Step 5: Run** `dotnet test`. Expected: all PASS.
- [ ] **Step 6: Commit** `feat: add sidetrack parents, schematic detail fields and the migration`.

### Task 3: App plumbing and scales

**Files:**
- Modify: `react/src/features/setup/{api.ts,ListsPage.tsx,ListEntryDialog.tsx,testData.ts,ListsPage.test.tsx}`, `react/src/features/wells/{api.ts,WellboreDialog.tsx,testData.ts}`, `react/src/features/wells/detail/{api.ts,testData.ts}`, `react/src/lib/api/errors.ts`
- Create: `react/src/features/wells/schematic/{scale.ts,scale.test.ts}`

**Interfaces:**
- Produces:
  - `componentSymbols`, `plugSymbols` (name -> number maps matching Task 1), `ComponentSymbol`, `PlugSymbol`, `componentSymbolLabels`, `plugSymbolLabels` in `setup/api.ts`; `symbol` on `ComponentType`, `PlugType`, `StringComponent`, `Plug`.
  - `WellboreDetail` gains `plugBackDepth`, `kickOffPoint`, `parentWellboreId`, `kellyBushingHeight`, `depthReference`; `Wellbore` (overview) gains `parentWellboreId`.
  - `scale.ts`:
    - `depthRange(detail: WellDetail, wellboreId: string): { top: number; bottom: number } | null`
    - `resolveWindow(range, from?: number, to?: number): { top: number; bottom: number }`
    - `depthScale(window, height: number): (depth: number) => number`
    - `widthScale(maxDiameter: number, halfWidth: number): (diameter: number) => number` (half-width in drawing units, floor of 1.5)
    - `axisTicks(window): number[]` (5 to 12 ticks at 1, 2, 2.5 or 5 x 10^n ft)

- [ ] **Step 1: Write the failing tests**

```ts
// scale.test.ts
it('ranges from 0 to the deepest of total depth, hole, strings, perforations and plugs')
it('returns null when the wellbore has nothing with a depth')
it('falls back to the full range for an empty or reversed window')
it('clamps a window that reaches outside the well')
it('maps depth linearly onto the height')
it('maps diameter onto half-width and never below the floor')
it('chooses 5 to 12 round ticks for ranges from 200 ft to 25,000 ft')
// ListsPage.test.tsx
it('shows and saves "Drawn as" for component types and plug types')
// WellOverviewPage.test.tsx
it('offers "Sidetracked from" only when the well has another wellbore, and saves it')
```

- [ ] **Step 2: Run** `npm test`. Expected: FAIL.
- [ ] **Step 3: Implement.** Map the four `WellStrap:Wellbores:*` parent codes to field `parentWellboreId`.
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add symbols, sidetrack parents and schematic scales to the app`.

### Task 4: Layout function, core

**Files:**
- Create: `react/src/features/wells/schematic/{layout.ts,layout.test.ts,layoutTestData.ts}`

**Interfaces:**
- Consumes: Task 3 scales and types.
- Produces:

```ts
export type ItemKind = 'hole' | 'cement' | 'casing' | 'tubing' | 'rods' | 'component' | 'perforation' | 'plug' | 'formation' | 'fluid-level' | 'depth-mark'
export type DetailTab = 'strings' | 'hole' | 'perforations' | 'plugs' | 'formations' | 'fluid-levels'
export interface SchematicItem {
  key: string                 // `${kind}:${recordId}`
  kind: ItemKind
  recordId: string
  name: string                // "Production casing, 0 to 8,400 ft"
  tab: DetailTab
  top: number; bottom: number // depths in feet
  y1: number; y2: number      // drawing units
  inner: number; outer: number // half-widths from the centre line (inner 0 for solid items)
  symbol?: ComponentSymbol | PlugSymbol
  assumed: boolean            // size was not recorded
  muted: boolean              // closed perforation or parent wellbore
  warning: string | null
  facts: { label: string; value: string }[]   // for the details panel, in display order
}
export interface SchematicLayout {
  width: number; height: number; centre: number
  window: { top: number; bottom: number }
  ticks: { depth: number; y: number }[]
  items: SchematicItem[]      // painting order: outermost first
  labels: SchematicLabel[]    // filled in Task 5
  assumed: string[]           // names of items drawn with an assumed size
  empty: boolean
}
export interface LayoutOptions { width: number; height: number; from?: number; to?: number; showClosedPerforations: boolean }
export function layoutSchematic(detail: WellDetail, wellboreId: string, options: LayoutOptions): SchematicLayout
```

Rules (spec 6.2 items 3 to 10, 6.3, 6.4):
- Only strings with `isInHole`, plugs with `isInHole`, perforations `isOpen` (plus closed ones, `muted`, when the option is on).
- Casing component: `outer` from its outside diameter; `inner` from its inside diameter or `outer` minus a wall of 8% of `outer`.
- Missing outside diameter: nearest sized component in the same string by sequence; else nominal by kind (casing 9.625 in for the outermost, each next string 70% of the one outside it; tubing 2.875; rods 0.875). `assumed = true`.
- Cement: between the cemented string's `outer` at that depth and the hole wall at that depth; if no hole there, the next string outward; if none, `outer` x 1.25. Split at every depth where either surface changes.
- Plug: `outer` = inside half-width of the innermost casing covering its top; x 0.5 when it does not block; nominal when there is no casing.
- Perforation: at the outside of the innermost casing covering it; open-hole ones at the hole wall.
- Fluid level: latest by date among the wellbore's completions; one item, inside the innermost casing.
- Depth marks: total depth and plug-back depth when present.
- Items wholly outside the window are dropped; partly inside are clipped in `y`, never in `top`/`bottom`.

- [ ] **Step 1: Write the failing tests**

```ts
it('draws nothing and reports empty for a wellbore with no records')
it('draws casing walls at each component\'s depths and diameter')
it('leaves out a pulled string and a removed plug')
it('puts cement between its casing and the hole wall')
it('puts cement against the next casing out where there is no hole section')
it('splits cement where the hole size changes')
it('gives a component with no diameter its neighbour\'s size and marks it assumed')
it('gives a string with no sizes at all a nominal width by kind and rank')
it('draws a string with no components as a stub at its top depth')
it('draws a plug inside the innermost casing, narrower when it does not block')
it('puts perforations on the innermost casing and open-hole ones on the hole wall')
it('mutes closed perforations and drops them when the option is off')
it('draws tubing inside casing and rods inside tubing')
it('draws two completions\' tubing side by side')
it('draws only the latest fluid level')
it('marks total depth and plug-back depth')
it('carries a record\'s warning onto its item')
it('draws oversize casing as recorded, overlapping the hole')
it('drops items outside the window and clips those that cross it')
it('names every item with its depths')
it('never produces a coordinate that is not a finite number')   // runs every fixture, including all-null sizes and depths
```

- [ ] **Step 2: Run** `npm test -- layout`. Expected: FAIL (module missing).
- [ ] **Step 3: Implement** `layoutSchematic` to the rules above.
- [ ] **Step 4: Run** `npm test -- layout`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the schematic layout function`.

### Task 5: Layout function: labels, formations and sidetracks

**Files:**
- Modify: `react/src/features/wells/schematic/{layout.ts,layout.test.ts,layoutTestData.ts}`

**Interfaces:**
- Produces:

```ts
export interface SchematicLabel { itemKey: string; side: 'left' | 'right'; text: string; anchorY: number; y: number }
export const labelHeight = 14   // drawing units; labels on one side are at least this far apart
```

Rules:
- Right side: one label per string at its bottom ("Production casing 5 1/2 in 17 lb/ft at 8,400 ft"; size and weight left out when unknown), one per non-pipe component, plug, perforation interval, fluid level, total depth and plug-back depth. Left side: formation tops.
- Spreading: sort by `anchorY`; push each label down to keep `labelHeight` from the one above; if the last runs past the height, shift the run up; order never changes.
- Formations: an item across the full width at its top, `kind: 'formation'`.
- Sidetrack (spec 6.5): when the wellbore has `parentWellboreId` and `kickOffPoint`, add the parent's hole, casing and cement above the kick-off point as `muted` items with keys prefixed `parent:`, one label with the parent's name, and a `depth-mark` "Sidetrack window" at the kick-off point. Follow parents until none, stopping at the first wellbore id seen twice.
- Fractions: diameters in labels as inches with common fractions (5.5 -> "5 1/2", 8.625 -> "8 5/8", 2.875 -> "2 7/8"), else up to three decimals.

- [ ] **Step 1: Write the failing tests**

```ts
it('labels each string at its shoe with size, weight and depth')
it('leaves size and weight out of a label when they are unknown')
it('labels non-pipe components, plugs, perforations, fluid level and depth marks on the right')
it('labels formation tops on the left and draws them across the full width')
it('spreads labels that would overlap and keeps their order')
it('shifts a run of labels up when it would run off the bottom')
it('writes diameters as inches with common fractions')
it('draws the parent\'s hole, casing and cement above the kick-off point, muted')
it('does not draw the parent\'s tubing, rods, perforations or plugs')
it('follows a sidetrack of a sidetrack to the first wellbore')
it('stops following parents after the first repeat')
it('draws a sidetrack alone when it has no parent or no kick-off point')
```

- [ ] **Step 2: Run** `npm test -- layout`. Expected: the new tests FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `npm test -- layout`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add labels, formations and sidetracks to the schematic layout`.

### Task 6: The Schematic tab

**Files:**
- Create: `react/src/features/wells/schematic/{SchematicTab.tsx,SchematicDrawing.tsx,symbols.tsx,DetailsPanel.tsx,ItemList.tsx,search.ts,SchematicTab.test.tsx}`
- Modify: `react/src/features/wells/WellLayout.tsx` (tab second after Overview), `WellLayout.test.tsx`, `react/src/routes/router.tsx`, `react/src/test/render.tsx`

**Interfaces:**
- Consumes: `layoutSchematic`, `useWellDetail(wellId, asOf)`, `useWell(wellId)`.
- Produces:
  - Route `/wells/$wellId/schematic` with search `{ wellbore?: string; asOf?: string; from?: number; to?: number; closed?: boolean }`, parsed by `parseSchematicSearch(raw)` (unknown or invalid values dropped; `asOf` after today dropped).
  - `SchematicDrawing({ layout, selectedKey, onSelect })` renders `<svg role="group" aria-label="Schematic of {wellbore}">`; each item a `<g role="button" tabIndex={0} aria-label={item.name} aria-pressed>`; assumed items `data-assumed`, muted `data-muted`.
  - `symbols.tsx`: `ComponentGlyph({ symbol, x, y, width, height })`, `PlugGlyph(...)`; every enum value handled, `Generic` a plain box.

- [ ] **Step 1: Write the failing tests**

```tsx
it('is the second tab and is marked current at its address')          // WellLayout.test
it('draws the first wellbore and names every item')
it('hides the wellbore selector for a single wellbore and switches wellbores through the address')
it('asks the server for the "as of" date and says which date is shown')
it('refuses an "as of" date after today')
it('says nothing was in the hole on that date')
it('says nothing is recorded and links to the Strings and Hole tabs')
it('zooms to the From and To depths and "Fit" clears them')
it('hides closed perforations when the box is cleared')
it('selects an item by click and by Enter and shows its facts')
it('links the selected item to the tab it is edited on')
it('shows a warning marker and the warning text for a flagged record')
it('lists assumed sizes')
it('shows the same items as a list in depth order')
it('keeps its view in the address so it can be linked')
```

- [ ] **Step 2: Run** `npm test -- Schematic WellLayout`. Expected: FAIL.
- [ ] **Step 3: Implement.** Drawing size 720 x 1100 units in a `viewBox`, scaled by CSS. Wheel zoom and drag pan call the same address update as the From/To boxes; they need no tests of their own beyond one: `it('zooms about the pointer with the wheel')`.
- [ ] **Step 4: Run** `npm test` and `npm run typecheck`. Expected: PASS.
- [ ] **Step 5: Commit** `feat: add the schematic tab`.

### Task 7: Print, download, demo symbols, guide

**Files:**
- Create: `react/src/features/wells/schematic/{exportSvg.ts,exportSvg.test.ts,PrintHeader.tsx}`
- Modify: `SchematicTab.tsx`, `SchematicTab.test.tsx`, `react/src/index.css` (print rules), `docs/operations/first-run.md`

**Interfaces:**
- Produces:
  - `schematicFileName(leaseName: string, wellNumber: string, asOf: string): string` -> `"{lease} {number} schematic {yyyy-mm-dd}.svg"` using only letters, digits, spaces and `. _ -`.
  - `serializeSvg(svg: SVGSVGElement, title: string): string` -> standalone SVG text with an `xmlns`, a `<title>`, inlined styles and no interactive attributes (`tabindex`, `role`, `aria-pressed` removed).

- [ ] **Step 1: Write the failing tests**

```ts
it('names the file from lease, well number and date, dropping other characters')
it('serialises a standalone SVG with its title and styles and without interactive attributes')
it('offers Print and Download SVG and starts a download named for the well')   // SchematicTab.test
it('shows the well header only in the print layout')
```

- [ ] **Step 2: Run** `npm test`. Expected: FAIL.
- [ ] **Step 3: Implement.** Print rules hide the site header, tabs, controls and details panel and size the drawing to one page. Add step 11 to `first-run.md`: run the upgrade command and rebuild; in `shared1` open Mesa Verde Unit # 9 Schematic (a liner hanging inside the production casing), # 10 (bridge plug with cement on it, no tubing), # 11 with "As of" set to a date before its last workover (different run dates in the details), # 12 (grey closed perforations below open ones), # 16 (warning marker, casing drawn wider than the hole), # 2H Sidetrack 1 after setting "Sidetracked from" (grey parent casing above the kick-off point); Print preview shows one page with the well's name.
- [ ] **Step 4: Run** `npm test`, `npm run typecheck`, `npm run build`, `dotnet test`. Expected: all PASS.
- [ ] **Step 5: Commit** `feat: add schematic print and download and extend the first-run guide`.
