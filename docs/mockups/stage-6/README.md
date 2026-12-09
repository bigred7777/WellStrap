# Stage 6 mockups: surveys and trajectory

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-6-surveys-design.md`.
All names and numbers are fictional demo data; the paths are generated.

| Screen | Mockup | Picture |
|---|---|---|
| Surveys tab | [surveys-tab.html](surveys-tab.html) | ![Surveys tab](images/surveys-tab.png) |
| Stations and header dialogs | [stations-dialog.html](stations-dialog.html) | ![Stations dialog](images/stations-dialog.png) |
| Schematic along the path, and TVD in lists | [schematic-path.html](schematic-path.html) | ![Schematic along the path](images/schematic-path.png) |

What they are meant to settle:

- Surveys are listed per wellbore; one is definitive and a plan is drawn
  dashed against it.
- Entered columns and calculated columns are told apart in the stations
  table.
- A pasted table is read whole or not at all, with every unreadable line
  named.
- The schematic keeps its straight view; "Along the path" lays the same
  items on the section view to one scale.
- Projected depths are marked wherever they appear.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
