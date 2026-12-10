# Stage 11 mockups: net production, partners and targets

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-10-wellstrap-stage-11-net-partners-targets-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| A well's net production and its targets | [well-net-and-targets.html](well-net-and-targets.html) | ![Net production and targets](images/well-net-and-targets.png) |
| Partners in a well, and the partner list | [partners.html](partners.html) | ![Partners](images/partners.png) |
| The net and target reports | [net-and-target-reports.html](net-and-target-reports.html) | ![Production against target](images/net-and-target-reports.png) |

What they are meant to settle:

- Gross and Net is a switch on the well's Production tab, and Net says
  which interests it used.
- A target is a daily rate over a period, compared with production over
  the days that are allocated.
- A well with no interest entered shows blank net figures and is counted
  as left out, never shown as gross or as zero.
- Partners are a list on the well's Overview with an optional interest
  each, and a Setup page keeps the list.
- Six reports and no new permission.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.

## What was built differently

- The Gross and Net switch sits above the chart, not beside "By month",
  because it changes the chart too.
- "Against target" compares the oil made on the days that had a target
  with the target for those days. A month with days outside the comparison
  says "3 days had no target" under the figure.
- A target is deleted from its Edit dialog: "Delete this target", then
  "Yes, delete it".
- The Partners card has Edit and Remove on each line, marks an inactive
  partner, and offers only partners that are not in the well already.
  Partner names are not links.
- Interests show with no more decimals than they need: 100%, 62.5%.
- Production against target has two day columns, "Days" and "Days with no
  target", and three columns for each of oil, gas and water (water has no
  difference column). Its headings do not change between Gross and Net;
  the line of filters says which was run.
- The line under a net report reads "1 well has an interest missing. Its
  net figures are blank and are not in the net totals."
- Partners by well has no total per well.
- The Setup page follows the other Setup pages: a "New partner" button and
  an Active or Inactive badge.
