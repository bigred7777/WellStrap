# WellStrap Stage 16: Graphs

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 16. Where they disagree, this document is right for stage 16.

Mockups: `docs/mockups/stage-16/`.

## 1. Intent

WellStrap holds a well's production, tests and fluid levels as dated figures
and shows them as tables. A table answers "what was it on the 4th?" and not
"is it falling?". After stage 16 the four places where the shape matters more
than the figure have a graph: a well's production over its life, a well's
tests, a well's fluid level, and a battery's month.

The research data holds nothing about graphs beyond one view that feeds a
survey plot. The old graphs were drawn by the client program. This stage is
designed from what the figures are for, not copied.

## 2. Goals, non-goals, anti-goals

**Goals**

- A well's production history: oil, water and gas together, for 90 days, a
  year, three years or the well's whole life, on a linear or a log scale,
  with the target where one is set.
- A well's tests over time: the oil, water and gas rates of each test.
- A well's fluid level over time, drawn as depth.
- A battery's month: each day's oil, water and gas, with the days that are
  not allocated marked.
- One small set of chart parts that all four share, so they look and behave
  the same.
- Every graph prints with its page in black on white, and carries its
  figures as a table for screen readers and for print.

**Non-goals**

- Graphs of injection volume and pressure, and graphs on the report pages.
- Zooming, dragging, or hovering for a value. The figures are in the table
  on the same page.
- Fitting a decline curve or forecasting.
- Changing the drilling depth chart or the survey plots, which stay as they
  are.
- A longer made-up history in the demo data. The demo has ninety days of
  production, so "All" shows three months there.

**Anti-goals**

- A graph that shows a figure the user may not see as a number. A graph is
  drawn only from what the page already gives that user.
- A graph that joins across a gap as if nothing was missing. A day or month
  with no figure breaks the line.
- A graph that can only be read in colour.

## 3. Constraints

- No chart library. The three charts the product has are plain SVG written
  in the app; these are too.
- No new permission. Whoever can see the figures sees the graph, limited to
  their own wells and batteries by the access rules already in force.
- No new table and no migration.
- Volumes are per day. Oil and water are barrels a day, gas is MCF a day.

## 4. Approaches

**How they are drawn**

1. *Plain SVG with a shared set of parts* (picked). An axis, a line that
   breaks at gaps, marks, a legend and a figures table, written once and
   used by all four graphs. No dependency, one look, prints as the page
   prints.
2. *A chart library.* Tooltips and zooming come free, but it is a new
   dependency with its own look, its own accessibility story and its own
   print behaviour, for four graphs.
3. *A picture made on the server.* Prints reliably, but cannot share the
   page's Gross or Net choice without a round trip and is harder to make
   accessible.

**Where the production history comes from**

1. *A new read on the production service* (picked): the well's days for a
   range, or its months for its whole life. The page today is given only
   ninety days and thirty-six months.
2. *Send every day of the well's life with the page.* Simple, and far too
   much for a well with twenty years behind it.

## 5. The shared parts

In `react/src/components/charts/`:

- `scale.ts`: a linear scale with round ticks, a log scale with decade
  ticks, and a time scale with month or year ticks. Pure functions with
  tests.
- `TimeChart`: the frame. Takes series (name, unit, points with a date and
  a value or null), optional horizontal steps (the target), optional shaded
  spans (days not allocated), a linear or log choice, and whether depth runs
  downward. Draws axes, grid, the series and a legend.
- `FiguresTable`: the same points as a table, hidden on screen from sighted
  users and shown in print.

Rules the frame keeps:

- A null value breaks the line. A single point between two gaps is drawn as
  a mark so it is not lost.
- Each series has a colour and its own mark and dash, so the graph reads in
  black and white: oil a solid line with round marks, water a dashed line
  with square marks, gas a dotted line with triangle marks.
- On a log scale a zero cannot be placed. It is drawn as an open mark on the
  bottom edge, and the legend says "0 shown at the bottom edge".
- The graph has an accessible name that says what it shows and its range,
  and its highest and latest figures, as the ninety-day graph does today.
- Series can be switched off and on from the legend. At least one stays on.

## 6. A well's production history

On the well's Production tab, in place of the "Last 90 days" graph.

- **Range:** 90 days, 1 year, 3 years, All. 90 days and 1 year draw one
  point a day. 3 years and All draw one point a month. The choice is kept
  in the address, as Gross and Net are.
- **What a monthly point is:** the month's allocated volume divided by the
  days that were allocated, so it is a rate that sits beside the daily
  points and the target. A month where some days of the well's producing
  time were not allocated is drawn with an open mark, and the table says how
  many days it rests on.
- **Scale:** Linear or Log. Log is what makes a steady decline a straight
  line.
- **Series:** oil, water, gas, on one axis. The legend gives the units. The
  page's Gross or Net choice applies; in Net a figure whose interest is
  missing is a gap, as it is in the tables.
- **Target:** in Gross, the target for each product is drawn as a thin
  stepped line over the days it covers. Targets are gross, so in Net they
  are not drawn and the legend says so.
- **Several completions:** added together, as the tables' totals are. A day
  on which any of them was not allocated is a gap.
- **Nothing to draw:** the sentence the tab shows today.

**Server.** `IProductionAppService.GetWellHistoryAsync(Guid id,
GetWellHistoryInput input)`, at `GET /api/app/production/{id}/well-history`.
`input.Range` is `Days90`, `Year1`, `Years3` or `All`. It returns the
completions (as the tab's read does), the points oldest first, and the
targets that fall in the range. A point is a date (the day, or the first of
the month), the completion, oil, water, gas, the days it rests on and the
days the completion was producing in the period. It needs Wells and
Production, and the well must be in the user's access, as the tab's read
does. The tab's existing read loses its ninety days, which nothing else
uses.

## 7. A well's tests

On the well's Tests tab, above the table. The tab already has every test.

- One point for each test: oil rate, water rate, gas rate.
- A test that is not used for allocation is drawn with an open mark.
- Range: 1 year, 3 years, All. Scale: Linear or Log.
- Several completions: a choice of completion above the graph, defaulting
  to the first. Tests of different zones are not added together.
- Fewer than two tests in the range: no graph, and a sentence saying so.

## 8. A well's fluid level

On the well's Fluid levels tab, above the table. The tab already has every
level.

- Depth to fluid in feet against the date, with depth running downward, so
  a falling level falls on the page.
- Producing levels are joined by a line. Static levels are separate open
  marks, not joined, since they answer a different question.
- A level marked not stable has a "?" beside its mark.
- Several completions: the same choice as on Tests.
- Fewer than two levels: no graph.

The tops of the perforations and the pump depth are not drawn. They would
help, and they need a rule for which string and which perforations count on
a given date. That is left for later.

## 9. A battery's month

On the battery month page, above the table of days. The page already has
every day.

- Each day's oil, water and gas as three lines over the month.
- A day on which a product was not allocated is shaded, with the reason the
  table gives in the figures table.
- Linear only. A month is too short for a log scale to help.
- A day with no figure is a gap.

## 10. Printing

Each of the four pages gets print rules: the range and scale choices and the
legend's switches are hidden, the graph is drawn in black with its marks and
dashes, the figures table is shown under it, and the graph is kept on one
page with its heading.

## 11. Who sees what

| Graph | Needs | Limited users |
|---|---|---|
| Production history | Wells and Production | Only wells in their access |
| Tests | Wells and Gauging | Only wells in their access |
| Fluid level | Wells | Only wells in their access |
| Battery month | Production | Only batteries in their access |

These are the rules the tabs and the page have today. The one new read is
added to the guard test that checks every service method against a user
whose access leaves the well out.

## 12. Testing

- Scales: round ticks, decade ticks, month and year ticks, a range of one
  value, a range that crosses zero.
- The frame: a gap breaks the line; a lone point is a mark; a zero on a log
  scale sits on the bottom edge; switching a series off removes it and the
  last one cannot be switched off; depth runs downward when asked; the
  figures table has every point.
- The history read: daily and monthly points; a month's rate is its volume
  over its allocated days; a partly allocated month says so; several
  completions; targets in the range; a well outside the user's access is
  not found; each permission is needed.
- Each page: the graph is there with its range and scale choices; the
  choice is kept in the address where the design says so; Net leaves the
  target out; too few points gives the sentence, not an empty frame.
- The route is added to the routes test.

## 13. Left to the builder

- Exact sizes, colours, tick density and the wording of accessible names.
- Whether the legend sits above or beside the graph on a narrow screen.
- Whether the existing ninety-day graph's file is rewritten or replaced.

## 14. Guide

A step in `docs/first-run.md`: open a demo well's Production tab and switch
range and scale; open its Tests and Fluid levels tabs; open a battery's
month; print one.

## 15. As built

Built as designed, with these differences and additions.

- **Gaps.** The history read returns a point only where the well has an
  allocation row. The graph fills in the days, or months, between its first
  and last point as gaps, so a day the battery was not gauged or a month
  with nothing allocated breaks the line.
- **A shut-in day** is allocated nothing, which is a figure. It counts
  among a month's days, as it does in the months table and against a
  target, so a month's rate can be lower than its producing-day rate.
- **Targets of several completions** are added where they overlap, as the
  points are.
- **Tests and fluid level graphs** run from the first to the last point
  drawn, not from the start of the range to today. A well with fewer than
  two tests or levels in all has no graph section; with two or more, but
  fewer than two in the range, it has the sentence.
- **The battery's graph** is headed "The month as a graph". A battery's
  own figure is drawn on a day that was not shared out; the shading says
  the sharing is missing.
- **On paper** the picture and legend are kept on one sheet and printed in
  grey; the figures table may run on to the next.
- **On a narrow screen** the picture keeps a width of 640 pixels and
  scrolls sideways.
- **A value under the pointer.** Each mark carries its date and value as a
  title, as the old ninety-day graph's points did. Lines without marks
  (a daily line of more than sixty points) do not.
- **The tab's old read** no longer returns ninety days of daily figures.
- **The mockups' evenly spaced points** are not how the built graphs draw:
  each point is at its date.

Files: `react/src/components/charts/` (scale, TimeChart, FiguresTable,
Choice), `ProductionHistory`, `TestsChart` and `FluidLevelChart` in
`react/src/features/wells/detail/`, `BatteryMonthChart` in
`react/src/features/production/`, and `GetWellHistoryAsync` on the
production service.
