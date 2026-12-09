# WellStrap Stage 6: Surveys and trajectory

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 6. Where they disagree, this document is right for stage 6.

Mockups: `docs/mockups/stage-6/`.

## 1. Intent

A well is not a straight line. Deviated and horizontal wells are measured by
directional surveys, and everything recorded by measured depth (a
perforation, a packer, a formation top) sits somewhere on that path. Until
now WellStrap has known only measured depth and drawn every wellbore
straight. After stage 6 a wellbore can carry its surveys, WellStrap works out
the path, shows true vertical depth beside measured depth where it matters,
and can draw the schematic bent along the path.

## 2. Goals, non-goals, anti-goals

**Goals**

- Record directional surveys on a wellbore: a header and its stations.
- Work out the path by minimum curvature and show it: a stations table with
  the calculated columns, a section view and a plan view.
- Compare a plan with the actual.
- Show true vertical depth beside measured depth on the wellbore's records.
- Draw the schematic along the path, as a second view next to today's.
- Enter several hundred stations without typing them one at a time.

**Non-goals**

- Stitching several surveys of one wellbore by depth. One survey is the
  path; a composite is entered as one survey.
- Converting between true, grid and magnetic north. The reference is a
  label.
- Anti-collision, spacing to neighbouring wells, lease-line distances, maps.
- Surface coordinates in a projection (state plane, UTM). North and east are
  offsets from the wellhead.
- Uploading survey files. Stations are pasted or typed.
- Writing the survey's figures over the kick-off point and end of curve that
  were entered by hand.

**Anti-goals**

- A calculated depth shown as if measured: anything projected beyond the last
  station, or derived from inclination alone, says so.
- Stored calculations that can disagree with the stations they came from.
- A bent schematic that puts a perforation in the wrong place along the
  wellbore.
- A paste that half-loads: a pasted table is taken whole or not at all.

## 3. What the study of the research data showed

Structure, rule and counts only, read through the read-only connection.

- A survey is a header (dates, type, company, a vertical-section azimuth, an
  active flag) and stations of measured depth, inclination and azimuth.
  Azimuth can be empty.
- The path is minimum curvature from surface. Each station gets course
  length, dogleg severity per 100 ft, true vertical depth, north, east,
  vertical section and closure. Results are stored and kept up by triggers.
- A station without azimuth gets no results at all. Below the last station a
  position is projected by holding the last angle.
- Surveys are rare but long: a few dozen wells, about 95 stations each on
  average and several hundred at most. About a third reach horizontal. Plans
  are stored as surveys of their own type and graphed against the actual.
- Surveys hang from the well, and one can continue from another; hardly any
  do.

## 4. Decisions

| # | Decision | Chosen |
|---|---|---|
| 1 | Where surveys belong | The wellbore. A sidetrack's path starts on its parent's path at the sidetrack's kick-off point. |
| 2 | What a survey is | Date, type (MWD, Gyro, Inclination only, Plan, Other), company, azimuth reference label, vertical-section azimuth, comments, stations. Several per wellbore. |
| 3 | Which survey is the path | One per wellbore marked definitive. Plans are kept and drawn dashed for comparison. No stitching. |
| 4 | Calculation | Minimum curvature from surface as vertical, or from the parent's path for a sidetrack. |
| 5 | Stations without azimuth | True vertical depth still calculated; north, east and the plots are not. |
| 6 | Stored or calculated | Calculated when read, by one pure function. |
| 7 | Below the last station | Projected to total depth holding the last angle, and marked as projected. |
| 8 | Entering stations | Paste from a spreadsheet with a checked preview, plus an editable grid. |
| 9 | Where TVD appears | Beside measured depth on perforations, formation tops, plugs and total depth. Kick-off point and end of curve stay as entered, with the survey's figures beside them. |
| 10 | Screens | A Surveys tab on the well: surveys per wellbore, the stations table, a section view and a plan view. |
| 11 | Schematic | A second view, "Along the path", offered when the wellbore has a path with azimuths. "Straight" stays as it is. |
| 12 | Demo data | Generated surveys on a handful of demo wells. |
| 13 | Permissions and access | Nothing new: the Wells permissions and the stage 5 limits apply. |

## 5. Approaches considered

**Where the calculation lives**

- *In the database, stored per station and kept up by triggers*, as the
  research data does. Results can go stale, and a second copy of the rule
  would be needed for previews and for depths between stations. Rejected.
- *In the browser only.* The schematic and plots need it there, but the
  perforations list, formation tops and any later report need TVD from the
  server. Rejected as the only home.
- *One pure function in the domain, run when read; the browser is given the
  finished path.* The server answers every "TVD at this depth" question and
  hands the screens a list of points to draw. A survey of a few hundred
  stations costs nothing to recalculate. **Chosen.**

**How the schematic follows the path**

- *Keep it straight and add a TVD axis.* Cheap, and still wrong for a
  horizontal well: the lateral is drawn as a mile of vertical hole.
- *Replace the straight drawing.* A vertical well gains nothing, and the
  straight view is the one people read equipment from.
- *A second view that bends the same items along the path.* The straight
  view stays; the bent one answers "where is it". **Chosen.**

## 6. Records

Two tables, tenant-scoped, deleted with their wellbore.

**Survey** (`WsSurveys`): wellbore, survey date, type, company (free text),
azimuth reference (true, grid, magnetic, unknown), vertical-section azimuth
(optional), whether it is the definitive survey, comments.

**Station** (`WsSurveyStations`): survey, measured depth, inclination,
azimuth (optional).

Rules:

- Measured depth is zero or more and unique within a survey; inclination is
  from 0 to 180; azimuth is from 0 up to but not including 360 (360 is taken
  as 0).
- A survey of type **Inclination only** has no azimuths. Any other type has
  an azimuth on every station whose inclination is not zero. A station at
  zero inclination may leave it out.
- At most one definitive survey per wellbore. Marking one unmarks the other.
  A **Plan** cannot be definitive.
- A station deeper than the wellbore's total depth is allowed and raises a
  warning on the well, like the other depth warnings: total depth is often
  the stale figure.
- Stations are saved as a set: a save replaces the survey's stations.

## 7. The calculation

One pure function: stations in, path out.

- Stations are taken in order of measured depth. If the first is deeper than
  zero, a tie-in comes before it: surface (depth 0, vertical, 0/0/0) for a
  wellbore without a parent; for a sidetrack, the parent's path at the
  sidetrack's kick-off point, with the parent's direction there. A sidetrack
  with no kick-off point, or whose parent has no path, ties in at surface
  and the well gets a warning saying so.
- Between consecutive stations, minimum curvature: the dogleg angle from the
  two directions, the ratio factor (1 when the dogleg is too small to
  divide by), and from them the change in north, east and true vertical
  depth.
- Each station gets: course length, dogleg severity in degrees per 100 ft,
  true vertical depth, north, east, closure distance and direction, and
  vertical section against the survey's vertical-section azimuth. When that
  azimuth is not given, the closure direction of the last station is used
  and shown as "calculated".
- **Without azimuths** (an Inclination-only survey): the same sums with
  every azimuth taken as zero give true vertical depth and course length
  exactly as minimum curvature would for a hole that does not turn. North,
  east, closure, vertical section and dogleg severity are left empty. TVD
  from such a survey is labelled "from inclination only".
- **A position at any measured depth**: on the arc between the two stations
  around it, by the same rule (a station is imagined at that depth with the
  direction interpolated along the arc). Above the first station it is on
  the tie-in. Below the last station it is projected along the last
  direction and flagged as projected.
- **Summary** per path: deepest station, true vertical depth there, greatest
  inclination and its depth, greatest dogleg severity and its depth, the
  first depth at which inclination passes 3 degrees ("kicks off about"),
  the first depth at which it passes 85 degrees ("lands about"), and lateral
  length from there to the last station.

Figures are held in double precision and rounded to the hundredth of a foot
or degree only when shown.

## 8. Where true vertical depth appears

When a wellbore has a definitive survey, the well's detail carries, for that
wellbore, a path: a list of points (measured depth, TVD, north, east,
vertical section, inclination) at every station and at least every 50 ft
between them, to total depth, with the projected part flagged.

- **Perforations, formation tops, plugs**: a TVD column beside the measured
  depths. Projected values carry a mark and a footnote.
- **Overview**: beside total depth, its TVD; beside kick-off point and end
  of curve, "survey: kicks off about 7,412" and "survey: lands about 8,930",
  as a comparison, never written back.
- A wellbore without a definitive survey shows none of this, and nothing
  else on those screens changes.

## 9. Screens

Mockups are in `docs/mockups/stage-6/`.

**Surveys tab** on the well, for anyone who can see the well.

- Per wellbore: its surveys, newest first, with date, type, company, number
  of stations, deepest station, and a "Definitive" badge. Actions for
  someone who may edit wells: add, edit header, edit stations, make
  definitive, delete.
- Choosing a survey shows its summary (section 7), its **stations table**
  (measured depth, inclination, azimuth, then the calculated columns: course
  length, TVD, north, east, vertical section, dogleg severity), and two
  plots:
  - **Section view**: TVD downward against vertical section, to the same
    scale on both axes.
  - **Plan view**: north against east, to the same scale on both axes, with
    the wellhead at the origin.
  Both draw the chosen survey solid, the wellbore's plan (if any, and if it
  is not the one chosen) dashed, and a sidetrack's parent path in grey. Each
  has a text alternative that states the summary. An Inclination-only survey
  shows the table with TVD and no plots, and says why.

**Stations dialog.** Two ways in, one result.

- **Paste**: a box for rows copied from a spreadsheet. Columns are measured
  depth, inclination and azimuth, separated by tabs, commas or spaces; a
  header row and blank lines are ignored; thousands separators are accepted.
  Under the box, a preview: how many stations were read, the depth range,
  and every line that could not be read, by line number and reason. Nothing
  is saved while any line is unread or any rule in section 6 is broken.
- **Grid**: the stations as rows that can be edited, added and removed, for
  small fixes.
- Saving replaces the survey's stations with what is shown.

**Schematic**: a switch, **Straight** | **Along the path**, shown only when
the chosen wellbore has a path with azimuths.

- Along the path, the drawing is the section view with the equipment on it:
  each casing, liner, tubing and rod string is a band following the path
  from its top to its bottom; perforations, plugs, packers and other symbols
  sit at their depth, turned to the direction of the hole there. Depth and
  horizontal distance are to the same scale, so angles are true; widths are
  exaggerated as they are in the straight view.
- A TVD axis on the left, vertical section along the bottom, and measured
  depth ticks along the path every 1,000 ft.
- Selecting, the details panel, the item list, search, zoom by depth range
  and the export work as in the straight view. Labels are replaced by the
  item list and hover, since side labels have nowhere to go on a lateral.
- The projected part of the path is dashed.

## 10. API

On the well detail service (auto routes, well id in the route):

- `POST /api/app/well-detail/{id}/survey` – add a survey (header, optional
  stations).
- `PUT /api/app/well-detail/{id}/survey` – change a header (survey id in the
  input, as the other well records do).
- `PUT /api/app/well-detail/{id}/survey-stations` – replace a survey's
  stations.
- `POST /api/app/well-detail/{id}/definitive-survey` – make one definitive.
- `DELETE /api/app/well-detail/{id}/survey` – delete.
- `GET /api/app/well-detail/{id}/survey` – one survey with stations and the
  calculated columns, its summary, and the comparison paths.

The well detail read gains, per wellbore, the survey list and the path of
section 8. Exact route spellings are pinned by the route test when built.

## 11. Permissions and access

Reading needs Wells; changing needs Edit wells; deleting needs Delete wells.
Every method goes through the stage 5 scope, and the guard test must pass
with the new methods.

## 12. Demo data

A new step, "Add demo surveys", for tenants loaded earlier, and part of a
fresh load. Generated, deterministic, nothing from the research data:

- one vertical well with an Inclination-only survey that drifts to 3
  degrees;
- one deviated well building to about 35 degrees and holding;
- two horizontal wells, each with a Plan and an MWD survey that wanders a
  little off it, on the demo wellbores already flagged horizontal, with
  kick-off points near the ones entered;
- one sidetrack whose survey starts at its kick-off point on its parent.

## 13. Testing

- The calculation against hand-worked cases: a vertical hole; a straight
  slant (TVD = depth × cos); a quarter-circle build (known radius); a turn
  at constant inclination; a published minimum-curvature example to the
  hundredth; azimuth wrapping through north; zero dogleg; a first station
  below surface; inclination only.
- A position between stations lies on the arc; at a station it equals the
  station; below the last it is projected and flagged.
- A sidetrack ties in on its parent at the kick-off point; without one it
  ties in at surface and warns.
- Record rules: each rule in section 6 broken and refused; definitive is one
  per wellbore; stations saved as a set.
- TVD on perforations, tops and plugs; absent without a definitive survey.
- Paste: tabs, commas, spaces, header row, thousands separators, blank
  lines, a bad line reported by number, duplicates, nothing saved when any
  line fails.
- Plots: the path's points, same scale on both axes, plan dashed, text
  alternative. No plots for inclination only.
- Schematic along the path: an item's band starts and ends at the path
  points of its top and bottom; a perforation in the lateral is drawn in the
  lateral; the switch appears only with a usable path; the straight view is
  unchanged.
- Access: the new methods refuse outside a limited user's scope (the guard
  test), and both tenant tiers.

## 14. Left to the builder

- How finely the path is sampled, at 50 ft or finer, provided arcs look
  like arcs.
- The plotting code (plain SVG, as the production chart is).
- How bands are offset from the path and joined at bends.
- The paste parser's tolerance beyond what section 9 lists.

## As built

Where this section and the ones above disagree, this section is right.

- A sidetrack's path is its parent's stations above the kick-off point, one
  station on the parent's path at that point, and its own stations below.
  Stations a sidetrack's survey repeats at or above the kick-off point are
  ignored.
- A survey's type cannot be changed to one its stations do not suit.
- A definitive survey with no stations gives the wellbore no path.
- A sidetrack survey's summary speaks of its own stations; kick-off, landing
  and lateral length come from the whole path from the wellhead.
- The server rounds what it hands the screens to the hundredth and samples
  the path at every station and at most 50 ft apart.
- A plan and a parent wellbore are drawn on the chosen survey's vertical
  section, not their own.
- The routes are `POST .../save-survey-stations/{surveyId}` and
  `POST .../make-survey-definitive/{surveyId}`.
- The demo has six surveys, not five: the sidetrack's parent has a gyro
  survey so that the sidetrack can be placed on it.
- The Surveys tab comes after Fluid levels. One survey is shown at a time.
- Schematic along the path: widths are the straight view's, scaled down so
  the widest is 16 units either side of the hole; the drawing is only as
  tall as the path's shape needs; the view is in the address (`view=path`);
  Ctrl and the wheel zoom about the middle of the depths shown and dragging
  does not move the view; items carry their names as hover titles instead
  of side labels; a component or plug too short to see is drawn long enough
  to click. The details panel's TVD and inclination are read from the
  path's points.
- The demo page's note after adding surveys names Mesa Verde Unit # 2H only;
  the second horizontal has to be found.
