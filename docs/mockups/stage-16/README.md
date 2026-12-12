# Stage 16 mockups: graphs

Drawn before building, to settle what each graph shows. The design is
`docs/superpowers/specs/2026-12-11-wellstrap-stage-16-graphs-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| A well's production history, on a log and a linear scale, and printed | [well-production-history.html](well-production-history.html) | ![Production history](images/well-production-history.png) |
| A well's tests over time, and its fluid level | [well-tests-and-fluid-level.html](well-tests-and-fluid-level.html) | ![Tests and fluid level](images/well-tests-and-fluid-level.png) |
| A battery's month | [battery-month.html](battery-month.html) | ![A battery's month](images/battery-month.png) |

What they are meant to settle:

- Oil, water and gas share one graph and one axis. Each has its own colour,
  dash and mark, so the graph reads in black and white.
- A day or month with no figure breaks the line. Nothing is joined across a
  gap.
- A monthly point is the month's allocated volume over the days that were
  allocated, so it sits beside daily figures and the target.
- The log scale is a choice on the well's graphs, because it is what makes a
  steady decline a straight line.
- Fluid level is drawn with depth running downward.
- On paper the choices are left off and every point is in a table.

In the mockups the points of the tests and fluid-level graphs are spaced
evenly. The built graphs place each point at its date.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
