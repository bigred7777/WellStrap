# Stage 3B mockups: well tests and injection

Drawn with the stage's design
(`docs/superpowers/specs/2026-12-08-wellstrap-stage-3b-well-tests-design.md`)
before anything was built. All names and numbers are fictional.

| Page | Shows | Picture |
|---|---|---|
| [test-sheet.html](test-sheet.html) | Well tests for a battery and day: by rates, by volumes over hours, a test not used for allocation, a refusal | [images/test-sheet.png](images/test-sheet.png) |
| [injection-sheet.html](injection-sheet.html) | Injection readings for a day by route: an estimate over missed days, a replaced meter with and without its adjustment | [images/injection-sheet.png](images/injection-sheet.png) |
| [well-tabs.html](well-tabs.html) | A well's Tests tab and Injection tab, with the dialogs that add and edit | [images/well-tabs.png](images/well-tabs.png) |

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history. What was built differently:

- Sheets list only wells that are active on the day (with the right class),
  plus any that already have an entry that day. A shut-in or plugged well is
  entered from its own tab.
- Well names are written as everywhere else in the product, "Mesa Verde
  Unit # 4".
- A test or reading is deleted with a **Delete** button on its row and a
  confirmation, as on the other well tabs, not with a button inside the
  dialog. Its date (and an injection reading's product) cannot be changed
  once saved: delete it and add it again.
- Each row of the test sheet has a **Clear** button, which empties the row
  and so removes a saved test.
- The well tests view lists batteries with a count of wells tested in the
  last 35 days; it has no date or filter of its own.
- The injection sheet shows barrels to the cent ("292.00 bbl"), and a gap's
  estimate with its total underneath ("1,200.00 bbl over 4 days").
- The Injection tab shows the full date on each row and has a Comments
  column.

