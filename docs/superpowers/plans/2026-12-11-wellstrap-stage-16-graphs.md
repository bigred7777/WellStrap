# Stage 16: Graphs — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Four graphs (a well's production history, tests and fluid level, and a battery's month) drawn from one shared set of SVG chart parts.

**Architecture:** A small chart kit in `react/src/components/charts/` (scales, a time chart frame, a figures table). One new read on the production service gives a well's history by day or by month. The other three graphs use what their pages already load.

**Tech stack:** ABP 11 application service, React 19, TypeScript, plain SVG, Vitest, Testing Library, msw.

**Spec:** `docs/superpowers/specs/2026-12-11-wellstrap-stage-16-graphs-design.md`

## Global Constraints

- No chart library. No new permission, table or migration.
- A null value breaks a line; nothing is joined across a gap.
- Every series has a colour and its own dash and mark: oil solid with round marks, water dashed with square marks, gas dotted with triangle marks.
- A graph is drawn only from figures the page already gives that user.
- Oil and water are barrels a day, gas is MCF a day.
- The research database's name, its rows and its identifiers never appear in the repository.
- No real agency, form, state or equipment maker is named.
- Commits are under Jeffrey Grizzle's name with the session trailers. Nothing is pushed without being asked.

## Review Focus

1. A well with one point only: a mark is drawn, not an empty frame, and scales do not divide by zero.
2. A log scale given a zero or a null: zero sits on the bottom edge with an open mark; null is a gap.
3. All values equal (a flat line, or all zero): the linear scale still has a range and ticks.
4. A month in which a product was allocated on no day while another was: that product's monthly point is null, not zero.
5. A limited user asking for the history of a well outside their access: not found, as the tab's read is.

Each has its test in the task that owns the code (tasks 1, 1, 1, 3, 3).

---

### Task 1: Scales

**Files:**
- Create: `react/src/components/charts/scale.ts`
- Test: `react/src/components/charts/scale.test.ts`

**Interfaces:**
- Produces:
  - `type Scale = { at(value: number): number; ticks: number[]; minor: number[] }` where `at` returns 0 at the low end and 1 at the high end.
  - `linearScale(values: number[], options?: { includeZero?: boolean }): Scale` (default `includeZero: true`)
  - `logScale(values: number[]): Scale` — ticks at decades, minor at 2 and 5 times each decade; values ≤ 0 are ignored for the range and `at` returns 0 for them.
  - `timeScale(from: string, to: string): { at(date: string): number; ticks: { date: string; label: string }[] }` — ISO dates; ticks at day 1 and 15 for up to 120 days, month starts up to 18 months, January and July up to 5 years, January beyond.

- [ ] **Step 1: Write the failing tests**

`scale.test.ts` with these cases and exact expectations:
  - `linearScale([3, 47, 82])`: ticks `[0, 20, 40, 60, 80, 100]`; `at(0) === 0`, `at(100) === 1`, `at(50) === 0.5`.
  - `linearScale([2800, 4400], { includeZero: false })`: first tick ≤ 2800, last tick ≥ 4400, 3 to 7 ticks.
  - `linearScale([5, 5, 5])`: at least two ticks, `at(5)` between 0 and 1.
  - `linearScale([0, 0])`: ticks `[0, 1]`.
  - `linearScale([])`: ticks `[0, 1]`.
  - `logScale([12, 96])`: ticks `[10, 100]`, minor `[20, 50]`, `at(10) === 0`, `at(100) === 1`, `at(0) === 0`.
  - `logScale([0.4, 3])`: ticks `[0.1, 1, 10]`.
  - `logScale([0, 0])`: ticks `[1, 10]`.
  - `timeScale('2026-09-13', '2026-12-11')`: tick dates are the 1st and 15th of each month in range; `at('2026-09-13') === 0`, `at('2026-12-11') === 1`.
  - `timeScale('2024-01-01', '2026-12-01')`: tick dates are each January 1 and July 1; a January label has the year (`Jan 2025`), a July label is `Jul`.
  - `timeScale('2026-12-01', '2026-12-01')`: `at('2026-12-01') === 0.5`, one tick.

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/components/charts/scale.test.ts`
Expected: FAIL, cannot find `./scale`.

- [ ] **Step 3: Implement `scale.ts`**

Round linear steps from 1, 2, 5 times a power of ten, aiming for 4 to 6 intervals.

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/components/charts/scale.test.ts`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat(react): scales for the chart parts`

---

### Task 2: The time chart and its figures table

**Files:**
- Create: `react/src/components/charts/TimeChart.tsx`, `react/src/components/charts/FiguresTable.tsx`, `react/src/components/charts/Choice.tsx`
- Test: `react/src/components/charts/TimeChart.test.tsx`

**Interfaces:**
- Consumes: Task 1's `linearScale`, `logScale`, `timeScale`.
- Produces:
  ```ts
  type SeriesKind = 'oil' | 'water' | 'gas' | 'level'
  type ChartPoint = { date: string; value: number | null; open?: boolean; note?: string }
  type ChartSeries = { key: string; kind: SeriesKind; label: string; points: ChartPoint[]; joined?: boolean }
  type ChartStep = { key: string; kind: SeriesKind; label: string; spans: { from: string; to: string; value: number }[] }
  type ChartProps = {
    title: string            // used in the accessible name
    from: string; to: string // ISO dates, the x range
    series: ChartSeries[]
    steps?: ChartStep[]
    shaded?: { from: string; to: string }[]
    shadedLabel?: string
    scale?: 'linear' | 'log' // default linear
    depth?: boolean          // true: larger values lower on the page, and zero is not forced into range
    unit: string             // text above the axis, e.g. "per day"
    notes?: string[]         // extra legend text
    dateLabel?: (date: string) => string // for the figures table; default a short date
    valueLabel?: (value: number) => string
  }
  function TimeChart(props: ChartProps): JSX.Element
  function FiguresTable(props: { caption: string; series: ChartSeries[]; dateLabel; valueLabel; extra?: { label: string; of: (date: string) => string } }): JSX.Element
  function Choice<T extends string>(props: { label: string; options: { value: T; label: string }[]; value: T; onChange(value: T): void }): JSX.Element
  ```
  - `TimeChart` renders `<figure>` holding an `<svg role="img" aria-label=...>`, a legend with one checkbox per series (`aria-label` "Show {label}"), and the `FiguresTable`.
  - Each drawn series is a `<g data-series={key}>`; each line segment a `<path data-segment>`; each mark has `data-mark` and, when open, `data-open`.
  - The legend and `Choice` carry `print:hidden`; the figures table carries `sr-only print:not-sr-only`.
  - `Choice` is the segmented button group the Production tab uses today (`aria-pressed` buttons in a group with the label as its accessible name).

- [ ] **Step 1: Write the failing tests** in `TimeChart.test.tsx`:
  - *a gap breaks the line*: one series with values `[1, 2, null, 4, 5]` renders 2 `[data-segment]` paths.
  - *a lone point is a mark*: values `[null, 3, null]` render 0 segments and 1 `[data-mark]`.
  - *one point only* (Review Focus 1): a single point, `from === to`: 1 mark, no `NaN` anywhere in the SVG markup.
  - *a flat series* (Review Focus 3): values `[5, 5, 5]`: 1 segment, no `NaN`.
  - *zero on a log scale* (Review Focus 2): `scale="log"`, values `[10, 0, 20]`: the zero's mark has `data-open` and its `cy` equals the bottom of the plot; the legend text contains "0 shown at the bottom edge".
  - *null on a log scale is a gap*: `scale="log"`, values `[10, null, 20]`: 0 segments, 2 marks.
  - *switching a series off*: two series; unchecking "Show Water" removes `[data-series="water"]`; the remaining checkbox is then disabled.
  - *depth runs downward*: `depth`, values `[3000, 4000]`: the mark for 4000 has a larger `cy` than the mark for 3000.
  - *unjoined series*: `joined: false` with three values renders 0 segments and 3 marks.
  - *steps and shading*: a step span renders `[data-step]`; a shaded span renders `[data-shaded]`.
  - *the figures table has every point*: 2 series of 3 dates: 3 body rows, each with the date and both values; a null value shows as an em dash.
  - *the accessible name*: contains the title, the from and to dates, and for each shown series its latest value.

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/components/charts/TimeChart.test.tsx`
Expected: FAIL, cannot find `./TimeChart`.

- [ ] **Step 3: Implement the three components**

The plot is a fixed `viewBox` of 900 by 260 scaled to the card's width. Colours: oil `#15803d`, water `#1d4ed8`, gas `#b91c1c`, level `#1d4ed8`; in print all strokes and fills are black (`print:` utilities or `currentColor`).

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/components/charts`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat(react): a time chart frame with a legend and a figures table`

---

### Task 3: A well's history from the production service

**Files:**
- Modify: `src/WellheadDynamics.WellStrap.Application.Contracts/Production/ProductionDtos.cs`
- Modify: `src/WellheadDynamics.WellStrap.Application/Production/ProductionAppService.cs`
- Modify: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Access/EveryServiceMethodTests.cs`
- Modify: `test/WellheadDynamics.WellStrap.HttpApi.Host.Tests/ApiRoutesTests.cs`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Production/WellHistoryTests.cs`

**Interfaces:**
- Produces, in `ProductionDtos.cs`:
  ```csharp
  public enum WellHistoryRange { Days90 = 0, Year1 = 1, Years3 = 2, All = 3 }
  public class GetWellHistoryInput { public WellHistoryRange Range { get; set; } }
  public class WellHistoryDto
  {
      public WellHistoryRange Range { get; set; }
      public bool Monthly { get; set; }                 // true for Years3 and All
      public DateOnly From { get; set; }                // first day drawn
      public DateOnly To { get; set; }                  // today
      public List<WellProductionCompletionDto> Completions { get; set; }
      public List<WellHistoryPointDto> Points { get; set; }  // oldest first, then by completion number
      public List<TargetDto> Targets { get; set; }           // those that overlap From..To
  }
  public class WellHistoryPointDto
  {
      public DateOnly Date { get; set; }      // the day, or the first of the month
      public Guid CompletionId { get; set; }
      public decimal? Oil { get; set; }       // per day; null when not allocated on any day of the period
      public decimal? Water { get; set; }
      public decimal? Gas { get; set; }
      public decimal? NetOil { get; set; }    // per day; null when the volume or its interest is missing
      public decimal? NetWater { get; set; }
      public decimal? NetGas { get; set; }
      public int OilDays { get; set; }        // days the figure rests on (1 or 0 for a daily point)
      public int WaterDays { get; set; }
      public int GasDays { get; set; }
      public int Days { get; set; }           // days the completion took part in a battery's allocation in the period
  }
  ```
  - `Task<WellHistoryDto> GetWellHistoryAsync(Guid id, GetWellHistoryInput input)` on `IProductionAppService`; route `GET /api/app/production/{id}/well-history`.
  - `WellProductionDto.Recent` is removed with `RecentDays`.
- Rules:
  - `From`: `Days90` today minus 89 days; `Year1` today minus one year plus a day; `Years3` the first of the month 35 months before this month; `All` the first of the month of the well's earliest allocated day, or of this month when it has none.
  - A monthly value is the sum of the product's allocated volumes in the month divided by the number of days it was allocated, rounded to two decimals. With no such day it is null.
  - Net monthly values are the sum of the days' net figures over the same count.
  - `[Authorize(WellStrapPermissions.Wells.Default)]`, and the class's Production permission, as `GetForWellAsync`; `await Scope.WellAsync(id)` first.

- [ ] **Step 1: Write the failing tests** in `WellHistoryTests.cs` (base `ProductionTestBase`, seeded as `A_wells_production_is_by_month_and_by_day_across_a_battery_change` is):
  - `Ninety_days_is_one_point_a_day_per_completion_oldest_first`
  - `A_day_with_a_product_not_allocated_has_no_figure_for_it_and_rests_on_no_day`
  - `Three_years_is_one_point_a_month_and_its_rate_is_the_volume_over_the_days_allocated` — a month with oil 30.00 on each of 10 allocated days and 5 further days with oil not allocated gives `Oil == 30.00m`, `OilDays == 10`, `Days == 15`.
  - `A_month_with_a_product_allocated_on_no_day_has_no_figure_for_it` (Review Focus 4) — water allocated, oil not: `Oil == null`, `OilDays == 0`, `Water != null`.
  - `All_starts_at_the_month_of_the_wells_first_allocated_day`
  - `A_well_with_nothing_allocated_has_no_points`
  - `Net_figures_use_the_interests_and_are_blank_without_them`
  - `Targets_that_overlap_the_range_come_with_it`
  - `A_well_outside_a_limited_users_access_is_not_found` (Review Focus 5)
  - `It_needs_wells_and_production`
  - In `EveryServiceMethodTests`: add `GetWellHistoryAsync` to the table with the well's ID.
  - In `ApiRoutesTests`: add `GET api/app/production/{id}/well-history`.

- [ ] **Step 2: Run to see them fail**

Run: `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "FullyQualifiedName~WellHistoryTests"`
Expected: build error, `GetWellHistoryAsync` does not exist.

- [ ] **Step 3: Implement the DTOs and the method; remove `Recent` and `RecentDays`**

Update the existing test `A_wells_production_is_by_month_and_by_day_across_a_battery_change` to read its days from the new method.

- [ ] **Step 4: Run to see them pass**

Run: `dotnet test test/WellheadDynamics.WellStrap.Tenancy.Tests --filter "FullyQualifiedName~Production|FullyQualifiedName~EveryServiceMethod"` and `dotnet test test/WellheadDynamics.WellStrap.HttpApi.Host.Tests`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat: a well's production history by day or by month`

---

### Task 4: The production history graph on the well's Production tab

**Files:**
- Modify: `react/src/features/production/api.ts`, `react/src/features/wells/detail/ProductionTab.tsx`, `react/src/features/wells/detail/ProductionTab.test.tsx`, `react/src/features/wells/detail/testData.ts` (or the production test data the tab's test uses)
- Create: `react/src/features/wells/detail/ProductionHistory.tsx`
- Delete: `react/src/features/wells/detail/ProductionChart.tsx`
- Test: `react/src/features/wells/detail/ProductionHistory.test.tsx`

**Interfaces:**
- Consumes: Task 2's `TimeChart`, `Choice`; Task 3's route.
- Produces:
  - In `api.ts`: types `WellHistory`, `WellHistoryPoint`, `WellHistoryRange = 'days90' | 'year1' | 'years3' | 'all'` (sent as 0 to 3), `useWellHistory(wellId, range)`; `WellProduction` loses `recent`.
  - `ProductionHistory({ wellId, net }: { wellId: string; net: boolean })`.
  - Address: `?range=year1|years3|all` (absent means 90 days) and `?scale=log` (absent means linear), kept beside `view`.
  - `historySeries(history: WellHistory, net: boolean): ChartSeries[]` exported for tests: completions added together per date; a date on which any completion's figure is null gives null; a monthly point is `open` when its product days are fewer than its `days`, with the note "rests on N of M days".

- [ ] **Step 1: Write the failing tests** in `ProductionHistory.test.tsx`:
  - the section is headed "Production history" and has a Range choice (90 days, 1 year, 3 years, All) and a Scale choice (Linear, Log);
  - 90 days is asked for first (the request has `Range=0`); choosing "3 years" asks with `Range=2` and puts `range=years3` in the address; choosing "Log" puts `scale=log` in the address;
  - opening the tab with `?range=all&scale=log` shows those choices pressed;
  - three series are drawn, labelled "Oil, bbl/d", "Water, bbl/d", "Gas, MCF/d";
  - gross with an oil target draws a step and the legend says "Oil target"; in net no step is drawn and the legend says "Targets are gross and are not drawn in Net";
  - `historySeries`: two completions 10 and 5 on a date give 15; one null gives null; a monthly point with `oilDays: 12, days: 30` is open with the note "rests on 12 of 30 days";
  - no points: "Nothing was allocated to this well in this range.";
  - net with every figure blank: "There is nothing to draw: the net figure is blank on every day."
  - In `ProductionTab.test.tsx`: drop the ninety-day chart cases that no longer apply and assert the tab shows "Production history".

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/features/wells/detail/ProductionHistory.test.tsx`
Expected: FAIL, cannot find `./ProductionHistory`.

- [ ] **Step 3: Implement, wire into `ProductionTab`, delete `ProductionChart.tsx`**

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/features/wells src/features/production && npx tsc -b`
Expected: PASS, no type errors. Then `git checkout react/tsconfig.tsbuildinfo`.

- [ ] **Step 5: Commit**

`feat(react): a well's production history graph`

---

### Task 5: Tests over time

**Files:**
- Modify: `react/src/features/wells/detail/TestsTab.tsx`, `react/src/features/wells/detail/TestsTab.test.tsx`
- Create: `react/src/features/wells/detail/TestsChart.tsx`
- Test: `react/src/features/wells/detail/TestsChart.test.tsx`

**Interfaces:**
- Consumes: `TimeChart`, `Choice`; the tab's existing tests data (`completions`, `tests` newest first).
- Produces: `TestsChart({ completions, tests })`. Range choice "1 year", "3 years", "All" (default 3 years) and Scale choice, both kept in component state. A "Completion" select when there is more than one, defaulting to the first.

- [ ] **Step 1: Write the failing tests**:
  - with three tests in range, a graph named "Tests over time" has series "Oil, bbl/d", "Water, bbl/d", "Gas, MCF/d" with three marks each;
  - a test with `useForAllocation: false` has open marks and the legend says "Open mark: a test not used for allocation";
  - choosing "1 year" leaves out a test from two years ago;
  - one test in range: no graph, and "A graph needs at least two tests in this range.";
  - two completions: a Completion select; choosing the second draws only its tests;
  - `TestsTab.test.tsx`: the tab shows the graph above the table.

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/features/wells/detail/TestsChart.test.tsx`
Expected: FAIL, cannot find `./TestsChart`.

- [ ] **Step 3: Implement and place above the table in `TestsTab`**

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/features/wells/detail`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat(react): a well's tests over time`

---

### Task 6: Fluid level over time

**Files:**
- Modify: `react/src/features/wells/detail/FluidLevelsTab.tsx`, `react/src/features/wells/detail/FluidLevelsTab.test.tsx`
- Create: `react/src/features/wells/detail/FluidLevelChart.tsx`
- Test: `react/src/features/wells/detail/FluidLevelChart.test.tsx`

**Interfaces:**
- Consumes: `TimeChart` with `depth`, `Choice`; the tab's levels (`date`, `depth`, `kind`, `isStable`, `completionId`).
- Produces: `FluidLevelChart({ completions, levels })`. Range choice as Task 5. Two series: "Producing level" (`kind: 'level'`, joined) and "Static level" (`joined: false`, open marks). A level with `isStable: false` has the note "not stable" and a "?" beside its mark.

- [ ] **Step 1: Write the failing tests**:
  - three producing levels: one segment, three marks; the deeper level's mark is lower on the page;
  - a static level is an open mark and is not joined to the producing line;
  - a level that is not stable has a "?" text beside it and "not stable" in the figures table;
  - one level only: "A graph needs at least two fluid levels in this range.";
  - the unit text is "depth to fluid, ft";
  - `FluidLevelsTab.test.tsx`: the graph is above the table.

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/features/wells/detail/FluidLevelChart.test.tsx`
Expected: FAIL, cannot find `./FluidLevelChart`.

- [ ] **Step 3: Implement (add an optional `mark?: string` text to `ChartPoint` in `TimeChart` for the "?", with its own test there) and place above the table**

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/features/wells/detail src/components/charts`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat(react): a well's fluid level over time`

---

### Task 7: A battery's month

**Files:**
- Modify: the battery month page in `react/src/features/production/` and its test
- Create: `react/src/features/production/BatteryMonthChart.tsx`
- Test: `react/src/features/production/BatteryMonthChart.test.tsx`

**Interfaces:**
- Consumes: `TimeChart`; the page's `batteryDays` (`date`, `oil`, `water`, `gas`, `oilStatus`, `waterStatus`, `gasStatus`) and `month`.
- Produces: `BatteryMonthChart({ month, days })`. The x range is the whole month. Series "Oil, bbl", "Water, bbl", "Gas, MCF". A day on which any product's status is not the allocated one is shaded; `shadedLabel` "Shaded: a day with a product not allocated". The figures table has an "Allocation" column naming the products not allocated that day.

- [ ] **Step 1: Write the failing tests**:
  - ten days of a 31-day month: three series of ten marks; the x range runs to the 31st (the last tick or the accessible name says so);
  - a day with oil not allocated is shaded and the figures table says "oil not allocated" for it;
  - no days: no graph;
  - there is no Scale choice;
  - the page's test: the graph is above the table of days.

- [ ] **Step 2: Run to see them fail**

Run: `cd react && npx vitest run src/features/production/BatteryMonthChart.test.tsx`
Expected: FAIL, cannot find `./BatteryMonthChart`.

- [ ] **Step 3: Implement and place above the days table**

- [ ] **Step 4: Run to see them pass**

Run: `cd react && npx vitest run src/features/production`
Expected: PASS.

- [ ] **Step 5: Commit**

`feat(react): a battery's month as a graph`

---

### Task 8: Print, the guide, and the record

**Files:**
- Modify: `react/src/components/charts/TimeChart.tsx` and its test (print classes), `docs/first-run.md`, the parent design's stage table and open items, `docs/superpowers/specs/2026-12-11-wellstrap-stage-16-graphs-design.md` (an "As built" section), `website/screens.html` and `website/images/mockups/` (the three stage 16 pictures, under "Production and allocation" and "Gauging, tests and injection")

- [ ] **Step 1: Write the failing test**: the chart's `<figure>` has `break-inside-avoid`; the legend's checkboxes and `Choice` are inside elements with `print:hidden`; the figures table has `print:not-sr-only`.

- [ ] **Step 2: Run to see it fail, then implement, then pass**

Run: `cd react && npx vitest run src/components/charts`
Expected: FAIL first, PASS after.

- [ ] **Step 3: Look at each of the four graphs**

Render each page with its test data to HTML with the built CSS, screenshot it with headless Chrome at desktop and phone width and with print media, and look. Fix what is wrong with a test first.

- [ ] **Step 4: Write guide step 25, the "As built" section, the parent design's row for stage 16, and add the three pictures to the website's screens page**

- [ ] **Step 5: Whole-suite check and commit**

Run: `cd react && npm test && npx tsc -b && npm run build`, then `dotnet test` alone.
Expected: all pass.

`docs: stage 16 as built, guide step 25, and the graphs on the website`
