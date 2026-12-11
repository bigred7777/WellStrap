# Stage 13 mockups: the monthly regulatory production report

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-10-wellstrap-stage-13-regulatory-report-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| The month: what is not ready, and the statement by regulatory ID | [regulatory-month.html](regulatory-month.html) | ![Regulatory month](images/regulatory-month.png) |
| The three reports and the file | [regulatory-reports.html](regulatory-reports.html) | ![Reports and the file](images/regulatory-reports.png) |
| Disposition codes, and where a code is given | [disposition-codes-and-setup.html](disposition-codes-and-setup.html) | ![Disposition codes](images/disposition-codes-and-setup.png) |

What they are meant to settle:

- A line is a month, a battery and a regulatory ID, and it balances:
  opening stock plus production less dispositions is closing stock.
- Nothing is left out quietly. A volume whose source has no code is under
  "No code", and production with no regulatory ID has its own line.
- The month page says what is not ready and blocks nothing.
- The codes are the tenant's own list. A meter type has an oil code and a
  gas code, a run ticket disposition has one, and one code for each
  product takes direct entry.
- The file is WellStrap's own plain layout, not an agency's upload format.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.

## What was built differently

- The month page has one card, "Oil and gas with no code", showing barrels
  and MCF side by side, where the mockup has "Oil with no code".
- A card that has nothing to report is white and cannot be opened. One
  list is open at a time, under the cards.
- A "Not allocated" line is grey and italic, with zeros where it has
  nothing. The No code columns are empty when zero.
- The reports take a from-month and a to-month and head each month's
  statement with its name. Stock columns have no total.
- The oil and gas statements leave out a line that has no figure for that
  product.
- Disposition codes: the Oil and Gas tables sit side by side on a wide
  screen and one above the other on a narrow one. Delete is offered only
  for a code no meter type or ticket disposition has. The dialog offers
  Product only for a new code.
- The file's columns are the active codes and any inactive code the month
  used.

