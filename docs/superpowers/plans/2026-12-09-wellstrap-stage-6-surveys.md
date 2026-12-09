# WellStrap Stage 6: Surveys and Trajectory Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A wellbore carries directional surveys; WellStrap works out its path, shows true vertical depth beside measured depth, plots the path, and can draw the schematic along it.

**Architecture:** Surveys and stations are two tenant-scoped tables under a wellbore. One pure domain function turns stations into a path by minimum curvature every time it is read; nothing calculated is stored. The well detail read carries each wellbore's surveys and the definitive survey's sampled path, so the browser draws plots and the bent schematic by interpolating points it was given.

**Tech Stack:** ABP 11 / .NET 11, EF Core (SQL Server; SQLite in tests), React 19, TypeScript, TanStack Query/Router, Tailwind v4, Vitest, msw. Plots and schematic are plain SVG.

**Spec:** `docs/superpowers/specs/2026-12-09-wellstrap-stage-6-surveys-design.md`

## Global Constraints

- The old system is called "research data" everywhere; nothing from it enters the repository.
- Calculated values are never stored. Doubles inside the calculation; rounding only when shown.
- Depths in feet, angles in degrees, dogleg severity in degrees per 100 ft.
- Every new service method goes through `Scope.WellAsync(id)` and must pass `EveryServiceMethodTests`.
- Reading needs `WellStrap.Wells`; changing `.Edit`; deleting `.Delete`.
- Error codes are `WellStrap:Surveys:<Rule>` with sentences in `en.json`. New routes are pinned in `ApiRoutesTests`; only a parameter named `id` goes in the route.
- Anything projected below the last station, or derived from inclination alone, is flagged in the data and marked on screen.
- The straight schematic and its tests do not change.
- Do not run `npm run build` while `dotnet test` runs. Long suites run in the background.

## Review Focus

1. Azimuth through north (350° to 10°), 360 entered as 0, and a station at zero inclination with no azimuth: the path must not swing or go empty.
2. Duplicate or unordered depths, a single station, and an empty survey: saved or refused cleanly, and nothing downstream (summary, plots, schematic, TVD columns) fails on them.
3. A sidetrack whose kick-off point is deeper than its parent's last station, or whose parent has only an inclination-only survey.
4. Depths asked for outside the path: above the first station, exactly at a station, below the last station (flagged projected), and on a wellbore with no definitive survey (no TVD shown, nothing changed).
5. A paste with mixed separators, a header row, thousands separators, trailing blank lines or Windows line endings; and a paste of several hundred rows staying responsive.

---

### Task 1: The path calculation

**Files:**
- Create: `src/WellheadDynamics.WellStrap.Domain/Wells/Surveys/Trajectory.cs`
- Test: `test/WellheadDynamics.WellStrap.Domain.Tests/Wells/Surveys/TrajectoryTests.cs`

**Interfaces — Produces:**
- `record StationInput(double MeasuredDepth, double Inclination, double? Azimuth)`
- `record TieIn(double MeasuredDepth, double Inclination, double Azimuth, double Tvd, double North, double East)` with `static TieIn Surface`
- `record PathStation(double MeasuredDepth, double Inclination, double? Azimuth, double CourseLength, double Tvd, double? North, double? East, double? VerticalSection, double? ClosureDistance, double? ClosureDirection, double? DoglegSeverity)`
- `record PathPoint(double MeasuredDepth, double Tvd, double? North, double? East, double? VerticalSection, double Inclination, double? Azimuth, bool IsProjected)`
- `record PathSummary(double DeepestStation, double TvdThere, double GreatestInclination, double GreatestInclinationDepth, double? GreatestDogleg, double? GreatestDoglegDepth, double? KicksOffAbout, double? LandsAbout, double? LateralLength)`
- `class Trajectory`:
  - `static Trajectory Calculate(IReadOnlyList<StationInput> stations, TieIn? tieIn = null, double? verticalSectionAzimuth = null)`
  - `IReadOnlyList<PathStation> Stations`, `PathSummary? Summary`, `bool HasPositions` (false when any needed azimuth is missing), `double VerticalSectionAzimuth`, `bool VerticalSectionAzimuthWasGiven`, `bool IsEmpty`
  - `PathPoint At(double measuredDepth)`
  - `IReadOnlyList<PathPoint> Sample(double toDepth, double step = 50)` — every station, at least every `step` feet between, to `toDepth`

- [ ] **Step 1:** Write `TrajectoryTests`:
  - `A_vertical_hole_has_tvd_equal_to_depth` — stations at 0/0, 5000/0: TVD 5000, north/east 0
  - `A_straight_slant_follows_cosine_and_sine` — tie-in at surface, stations 1000/30/90 and 2000/30/90: between them ΔTVD = 1000·cos30 = 866.03, Δeast = 500.00, dogleg 0
  - `A_quarter_circle_build_has_its_radius` — 0° at 1000 building 10°/100 ft to 90° at 1900, azimuth 0: radius 572.96; at the end ΔTVD = 572.96, Δnorth = 572.96 (to 0.01); every dogleg severity 10.00
  - `A_worked_example_is_matched_to_the_hundredth` — from tie-in (3500, 15, 20, 0, 0, 0) to station (3600, 25, 45): dogleg 12.95°, ratio factor 1.00428, ΔTVD 94.01, Δnorth 27.22, Δeast 19.45, dogleg severity 12.95 (worked outside the implementation; the arithmetic goes in the test's comment)
  - `Azimuth_through_north_takes_the_short_way` — 350° to 10° at constant 30°: dogleg ≈ 9.99°, east change ≈ 0, not a swing through south
  - `Three_sixty_is_north` — 360 behaves as 0
  - `Zero_inclination_needs_no_azimuth` — a null azimuth at 0° inclination still gives positions for the stations after it
  - `A_first_station_below_surface_is_tied_in_from_surface` — first station 500/2/90: course from 0, vertical at surface
  - `Inclination_only_gives_tvd_and_no_positions` — all azimuths null with inclination > 0: `HasPositions` false, TVD present and equal to the zero-azimuth sum, north/east/dogleg null
  - `A_tie_in_carries_position_and_direction` — tie-in (2000, 10, 180, 1990, -100, 5): first course starts there
  - `A_point_between_stations_is_on_the_arc` — on the quarter-circle, At(1450): TVD and north equal the circle's at 45°; At(a station) equals the station
  - `Below_the_last_station_is_projected_straight` — At(last + 100) holds direction, `IsProjected` true; above it false
  - `Sample_includes_every_station_and_no_gap_over_the_step`
  - `Vertical_section_uses_the_given_azimuth_or_the_last_closure` — given 90: VS = east; not given: VS of last station = its closure distance, `VerticalSectionAzimuthWasGiven` false
  - `The_summary_names_kick_off_landing_and_lateral` — vertical to 7400, build to 90 by 8300, lateral to 13400: kicks off about the first depth past 3°, lands about the first past 85°, lateral = last − landing; null landing on a slant well
  - `Stations_are_taken_in_depth_order_whatever_order_they_arrive_in`
  - `One_station_and_none` — one station: a path from the tie-in; none: `IsEmpty`, `At` returns the tie-in straight down, no summary
- [ ] **Step 2:** Run `dotnet test test/WellheadDynamics.WellStrap.Domain.Tests --filter "FullyQualifiedName~TrajectoryTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement `Trajectory`. Dogleg from direction vectors (dot product, clamped); ratio factor 1 when the dogleg is under 1e-7 rad; a point on an arc by rotating the upper direction toward the lower by the fraction of the dogleg.
- [ ] **Step 4:** Run the filter. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 2: Survey records and their rules

**Files:**
- Create: `Domain.Shared/Wells/SurveyEnums.cs`, `Domain/Wells/Surveys/{Survey.cs, SurveyStation.cs, SurveyManager.cs, WellPaths.cs}`
- Modify: `WellStrapDbContext` (`WsSurveys` index `WellboreId`; `WsSurveyStations` unique `SurveyId+MeasuredDepth`), migration `AddSurveys`, `WellDetailCleaner`, `WellChecker`, `WellStrapDomainErrorCodes`, `en.json`
- Test: `test/WellheadDynamics.WellStrap.Tenancy.Tests/Wells/Surveys/{SurveyTestBase.cs, SurveyManagerTests.cs, WellPathsTests.cs}`

**Interfaces — Produces:**
- `enum SurveyType { Mwd = 1, Gyro = 2, InclinationOnly = 3, Plan = 4, Other = 5 }`, `enum AzimuthReference { Unknown = 0, TrueNorth = 1, GridNorth = 2, MagneticNorth = 3 }`
- `Survey` (WellId, WellboreId, SurveyDate, Type, Company?, AzimuthReference, VerticalSectionAzimuth?, IsDefinitive, Comments?), `SurveyStation` (SurveyId, MeasuredDepth decimal(9,2), Inclination decimal(6,2), Azimuth decimal(6,2)?)
- `record SurveyValues(DateOnly SurveyDate, SurveyType Type, string? Company, AzimuthReference AzimuthReference, decimal? VerticalSectionAzimuth, string? Comments)`, `record StationValues(decimal MeasuredDepth, decimal Inclination, decimal? Azimuth)`
- `SurveyManager`: `CreateAsync(Well, Guid wellboreId, SurveyValues, bool definitive)`, `UpdateAsync(Survey, SurveyValues)`, `SetStationsAsync(Survey, IReadOnlyList<StationValues>)` (replaces the set), `MakeDefinitiveAsync(Survey)`, `DeleteAsync(Survey)`
- `WellPaths` (domain service): `Task<Trajectory?> OfWellboreAsync(Well well, Guid wellboreId)` (the definitive survey's path with its tie-in; null without one), `Task<Trajectory> OfSurveyAsync(Well well, Survey survey)`, `Task<TieIn> TieInAsync(Well well, Wellbore wellbore)` and whether it fell back to surface
- Codes: `WellStrap:Surveys:DepthOutOfRange`, `InclinationOutOfRange`, `AzimuthOutOfRange`, `DuplicateDepth`, `AzimuthRequired`, `AzimuthNotAllowed`, `PlanCannotBeDefinitive`, `NotInThisWell`
- Warnings (new kinds on `WellChecker`): a station below the wellbore's total depth; a sidetrack tied in at surface for want of a kick-off point or a parent path

- [ ] **Step 1:** Tests:
  - each rule broken and refused with its code (depth < 0; inclination > 180; azimuth 360.01 and −1; 360 stored as 0; duplicate depth; missing azimuth at inclination > 0 on an MWD; an azimuth on Inclination only; zero-inclination station without azimuth accepted)
  - stations are replaced as a set and read back in depth order
  - one definitive per wellbore: marking a second unmarks the first; a Plan refused; changing a definitive survey's type to Plan refused
  - a survey of another well, or a wellbore of another well, is `NotInThisWell`
  - deleting a wellbore or a well deletes its surveys and stations
  - `WellPaths`: none without a definitive survey; a sidetrack ties in on its parent at the kick-off point with the parent's direction and position; with no kick-off point, or a parent without a path, or a parent with an inclination-only path, ties in at surface and the well has the warning; a kick-off point below the parent's last station ties in on the projection
  - warning when a station is below total depth; none when it is not
  - both tenant tiers
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~Surveys"` on the Tenancy tests. Expected: does not compile.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run the filter and the EF tests. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 3: Service, the detail read and TVD

**Files:**
- Modify: `Application.Contracts/Wells/Detail/{IWellDetailAppService.cs, WellDetailDtos.cs}`, `Application/Wells/Detail/{WellDetailAppService.cs, WellDetailAppService.Build.cs}`; create `Application/Wells/Detail/WellDetailAppService.Surveys.cs`; `ApiRoutesTests`
- Test: `Tenancy.Tests/Wells/Surveys/SurveyAppServiceTests.cs`; `Tenancy.Tests/Access/EveryServiceMethodTests.cs` must pass unchanged or with a one-line addition

**Interfaces — Produces:**
- `IWellDetailAppService`: `AddSurveyAsync(Guid id, SaveSurveyDto input)`, `UpdateSurveyAsync(Guid id, Guid surveyId, SaveSurveyDto input)`, `SaveSurveyStationsAsync(Guid id, Guid surveyId, SaveStationsDto input)`, `MakeSurveyDefinitiveAsync(Guid id, Guid surveyId)`, `DeleteSurveyAsync(Guid id, Guid surveyId)` — each returns `WellDetailDto`; `GetSurveyAsync(Guid id, Guid surveyId)` returns `SurveyDetailDto`
- `SaveSurveyDto { Guid WellboreId; DateOnly SurveyDate; SurveyType Type; string? Company; AzimuthReference AzimuthReference; decimal? VerticalSectionAzimuth; bool IsDefinitive; string? Comments; List<StationDto>? Stations }`, `SaveStationsDto { List<StationDto> Stations }`, `StationDto { decimal MeasuredDepth; decimal Inclination; decimal? Azimuth }`
- `WellboreDetailDto` gains `List<SurveyDto> Surveys` (id, date, type, company, azimuth reference, VS azimuth, isDefinitive, comments, stationCount, deepestStation) and `WellPathDto? Path` (`SurveyId`, `HasPositions`, `FromInclinationOnly`, `VerticalSectionAzimuth`, `LastStationDepth`, `TiedInAtSurface`, `PathSummaryDto Summary`, `List<PathPointDto> Points` to total depth or the last station if deeper)
- `SurveyDetailDto { SurveyDto Survey; double VerticalSectionAzimuth; bool VerticalSectionAzimuthWasGiven; bool HasPositions; PathSummaryDto? Summary; List<PathStationDto> Stations; List<PathPointDto> Points; List<PathPointDto>? PlanPoints; List<PathPointDto>? ParentPoints }`
- Perforation, formation top and plug DTOs gain `double? TopTvd`/`BottomTvd` (or `Tvd` for a single depth) and `bool TvdIsProjected`; `WellboreDetailDto` gains `double? TotalDepthTvd`
- Routes pinned as generated (expected: `POST /api/app/well-detail/{id}/survey`, `PUT .../{id}/survey/{surveyId}`, `PUT .../{id}/survey-stations/{surveyId}` or as ABP spells them — whatever the route test prints is what is pinned, and the React API uses the same)

- [ ] **Step 1:** Tests:
  - add with stations, read back in the detail with counts; update header; replace stations; make definitive; delete; each needs its permission (`Permissions.Deny`)
  - `GetSurveyAsync`: stations carry the calculated columns equal to `Trajectory` for the same input; the summary; `PlanPoints` when the wellbore has a plan and this is not it; `ParentPoints` for a sidetrack; no positions for inclination only
  - the detail's `Path`: null without a definitive survey; points to total depth with the part below the last station flagged; `FromInclinationOnly` set for that type
  - TVD on a perforation, a formation top, a plug and total depth equals `Trajectory.At`; flagged when below the last station; null on a wellbore without a definitive survey and on the other wellbore of the same well
  - a child id of another well is refused; a limited user outside the well gets not found (covered by the guard test passing)
- [ ] **Step 2:** Run `--filter "FullyQualifiedName~SurveyAppServiceTests"`. Expected: does not compile.
- [ ] **Step 3:** Implement; pin routes.
- [ ] **Step 4:** Run `--filter "FullyQualifiedName~Surveys|FullyQualifiedName~EveryServiceMethodTests|FullyQualifiedName~WellDetail"` and `ApiRoutesTests`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 4: Demo surveys

**Files:**
- Create: `Domain/DemoData/{DemoSurveyPlan.cs, DemoSurveyPlanBuilder.cs, DemoSurveyLoader.cs}`
- Modify: `DemoDataAppService` (`AddSurveysAsync`, status `CanAddSurveys`, full load includes surveys after detail), contracts, codes `WellStrap:DemoData:SurveysAlreadyLoaded`, `ApiRoutesTests`
- Test: `Domain.Tests/DemoData/DemoSurveyPlanBuilderTests.cs`, `Tenancy.Tests/DemoData/DemoSurveyTests.cs`

- [ ] **Step 1:** Tests: the plan is deterministic (same twice); it has one inclination-only survey whose greatest inclination is about 3°, one deviated survey holding about 35°, two horizontal wells each with a Plan and a definitive MWD on wellbores already flagged horizontal (landing within 300 ft of the entered end of curve, MWD within 150 ft of its plan at every station), and one sidetrack survey starting at its kick-off point; every planned survey passes `SurveyManager`'s rules; loading twice is refused; after a load the horizontal wells' detail has a path with positions and TVD on their perforations; a fresh full load includes surveys; the pinned hashes of earlier demo plans are unchanged.
- [ ] **Step 2:** Run the two filters. Expected: does not compile.
- [ ] **Step 3:** Implement. Choose wells from the existing demo plans by their flags; change no earlier plan.
- [ ] **Step 4:** Run the filters, then the DemoData tenancy tests in the background. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 5: Survey API, paste parser and the dialogs

**Files:**
- Create: `react/src/features/wells/surveys/{api.ts, parseStations.ts, parseStations.test.ts, SurveyDialog.tsx, StationsDialog.tsx, StationsDialog.test.tsx, SurveyDialog.test.tsx, testData.ts, labels.ts}`
- Modify: `react/src/features/wells/detail/api.ts` (types for surveys, path and TVD fields)

**Interfaces — Produces:**
- `parseStations(text: string): { stations: Station[]; problems: { line: number; text: string }[]; linesRead: number }` with `Station = { measuredDepth: number; inclination: number; azimuth: number | null }`
- `checkStations(stations: Station[], type: SurveyType): { line?: number; text: string }[]` — the record rules, mirrored for immediate feedback
- hooks `useSurvey(wellId, surveyId)`, `useAddSurvey(wellId)`, `useUpdateSurvey(wellId)`, `useSaveStations(wellId, surveyId)`, `useMakeDefinitive(wellId)`, `useDeleteSurvey(wellId)`; `surveyTypeLabels`, `azimuthReferenceLabels`

- [ ] **Step 1:** Tests:
  - `parseStations`: tabs, commas, runs of spaces, semicolons; a header row skipped; blank and trailing lines skipped; `\r\n`; thousands separators (`7,400.5` in a tab-separated row; in a comma-separated row the comma separates); two columns accepted as depth and inclination with no azimuth; a non-number reported with its line; too few or too many columns reported; 500 rows parsed
  - `checkStations`: duplicate depth named with both lines; out-of-range values; azimuth required or not allowed by type; 360 accepted
  - `StationsDialog`: paste shows "N stations from A to B ft" and lists problems; Save disabled while any problem; saving sends the whole list sorted by depth and closes; the grid edits, adds and removes rows and saves the same shape; opening shows the survey's current stations in the grid; a server refusal is shown
  - `SurveyDialog`: required date and type; "definitive" unavailable for a Plan; vertical-section azimuth optional and 0–360; add posts and then opens the stations dialog; edit puts
- [ ] **Step 2:** Run `npx vitest run src/features/wells/surveys`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run it. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 6: The Surveys tab

**Files:**
- Create: `react/src/features/wells/surveys/{SurveysTab.tsx, SurveysTab.test.tsx, PathPlot.tsx, PathPlot.test.tsx, SurveySummary.tsx}`
- Modify: `WellLayout.tsx` (tab "Surveys" before "Schematic"), `routes/router.tsx` (`/wells/$wellId/surveys`), `test/render.tsx`, `WellLayout.test.tsx`

**Interfaces — Produces:**
- `PathPlot({ kind: 'section' | 'plan', points, planPoints?, parentPoints?, label })` — SVG, one scale on both axes, `role="img"` with the label; `plotScale(extents, width, height)` exported for tests

- [ ] **Step 1:** Tests:
  - surveys listed per wellbore, newest first, with type, company, station count, deepest station and the Definitive badge; a wellbore without surveys says so
  - actions by permission: add, header, stations, make definitive (not on a Plan, not on the definitive one), delete with a confirmation
  - choosing a survey loads it and shows the summary (with "entered" kick-off point and end of curve beside the survey's), the stations table with entered and calculated columns to two decimals, and both plots; the definitive survey is chosen by default
  - "calculated" beside a vertical-section azimuth that was not given; the projected note when total depth is past the last station
  - an Inclination-only survey shows TVD, no positions columns, no plots, and the reason
  - `PathPlot`: the polyline has a point per path point; x and y use one scale (a 1000 × 1000 square stays square); the plan is dashed, the parent grey; the plan view puts the wellhead at the origin and north up; empty points draw nothing; the accessible name is the label
  - the tab is in the well's navigation for anyone who can see the well
- [ ] **Step 2:** Run `npx vitest run src/features/wells/surveys src/features/wells/WellLayout.test.tsx`. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run it. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 7: True vertical depth in the lists

**Files:**
- Modify: `react/src/features/wells/detail/{PerforationsTab.tsx, FormationsTab.tsx, PlugsTab.tsx}`, `WellOverviewPage.tsx` (wellbore card), their tests; create `react/src/features/wells/surveys/Tvd.tsx`

- [ ] **Step 1:** Tests: with a path, each list has a TVD column with the server's figures to the foot ("8,361 to 8,362" for an interval), a "projected" mark where flagged, and "from inclination only" in the column heading's hint for such a path; without a path there is no TVD column and the tables are as before; the overview shows total depth's TVD and, beside kick-off point and end of curve, "survey: kicks off about …" and "survey: lands about …".
- [ ] **Step 2:** Run the four test files. Expected: FAIL.
- [ ] **Step 3:** Implement.
- [ ] **Step 4:** Run `npx vitest run src/features/wells`. Expected: PASS.
- [ ] **Step 5:** Commit.

### Task 8: The schematic along the path

**Files:**
- Create: `react/src/features/wells/schematic/{pathLayout.ts, pathLayout.test.ts, PathDrawing.tsx}`
- Modify: `SchematicTab.tsx`, `SchematicTab.test.tsx`, `exportSvg.ts` if the export needs the new root

**Interfaces — Consumes:** `layoutSchematic` items (`top`, `bottom`, `inner`, `outer`, `kind`, `symbol`, `muted`, `key`) and the wellbore's `path.points`.
**Interfaces — Produces:**
- `pointAt(points, measuredDepth): { x: number; y: number; angle: number; projected: boolean }` (x = vertical section, y = TVD, in feet; linear between the given points)
- `layoutAlongPath(layout: SchematicLayout, points: PathPoint[], options: { width: number; height: number }): PathLayout` with `bands: { key; kind; muted; selected?; polygon: [number, number][] }[]`, `symbols: { key; x; y; angle; symbol }[]`, `depthTicks`, `tvdTicks`, `sectionTicks`, `projectedFrom: number | null`, one `scale` for both axes

- [ ] **Step 1:** Tests:
  - `pointAt`: at a given point, between two (halfway), before the first and past the last (clamped to the ends, past the last flagged when the last point is)
  - `layoutAlongPath`: one scale for x and y; a band's first and last centre points are the path points of the item's top and bottom; a band in the vertical part is as wide as its item's outer width and vertical; in the lateral it is horizontal; a perforation at 11,220 ft sits at the path point for 11,220 ft with the hole's angle there; the depth window limits what is drawn; measured-depth ticks every 1,000 ft; `projectedFrom` is the last station when total depth is deeper
  - `SchematicTab`: the Straight | Along the path switch appears only when the chosen wellbore's path has positions; Straight is the default and renders exactly as before (existing tests untouched); along the path, the items are present as bands with the same accessible names, selecting one fills the details panel with its TVD and inclination added, the item list and search still work, and the export contains the path drawing
- [ ] **Step 2:** Run `npx vitest run src/features/wells/schematic`. Expected: FAIL (new tests only).
- [ ] **Step 3:** Implement. Bands are offset along the normal at each sampled point; no side labels in this view.
- [ ] **Step 4:** Run it. Expected: PASS, with every pre-existing schematic test unchanged.
- [ ] **Step 5:** Commit.

### Task 9: Demo button, guide and wrap-up

**Files:** `react/src/features/demo-data/*` ("Add demo surveys"), `docs/operations/first-run.md` (step 16), `docs/mockups/stage-6/README.md` (what was built differently), parent design open items, spec "As built".

- [ ] Demo button with its refusal test, offered after demo detail is in.
- [ ] Guide step 16: upgrade (two tables); add demo surveys; open a horizontal demo well's Surveys tab and read the summary, table and plots; paste a small table with a bad line and see it refused; TVD on its perforations; the schematic's "Along the path"; the sidetrack; an inclination-only well.
- [ ] Full `dotnet test` (background, poll), `npm test`, type check, build. Look at the Surveys tab, the stations dialog and the bent schematic rendered with sample data.
- [ ] Final review against the Review Focus list; fix Critical and Important findings test-first; ledger the rest.
