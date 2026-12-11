# Stage 14 mockups: pumping units and their inspections

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-11-wellstrap-stage-14-pumping-units-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| The well's Pumping unit tab | [well-pumping-unit.html](well-pumping-unit.html) | ![Pumping unit tab](images/well-pumping-unit.png) |
| The unit, inspection, take-off and setup dialogs | [unit-and-inspection-dialogs.html](unit-and-inspection-dialogs.html) | ![Dialogs](images/unit-and-inspection-dialogs.png) |
| The three reports | [pumping-unit-reports.html](pumping-unit-reports.html) | ![Reports](images/pumping-unit-reports.png) |

What they are meant to settle:

- The machine and the visit are two records. The nameplate is typed once,
  on the unit; an inspection carries only what was measured and seen.
- A unit belongs to a completion and is dated. Swapping a unit keeps the
  old one and its inspections.
- Twelve fixed parts, each Good, Fair, Poor or Not checked. Not checked is
  not Good.
- Expected speed is worked out from the sheaves, motor speed and gear
  ratio, and shown beside what the last inspection and the last well test
  measured. Nothing is reconciled.
- A unit is due the tenant's interval after its last inspection, or after
  it was set when it has never had one.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.

## What was built differently

- Cards leave out a fact nobody typed, so a unit with little recorded
  shows short cards.
- Each inspection row has Edit in place of Open; delete is inside the
  dialog, for those who may.
- An earlier unit has Open, which shows its cards and inspections under
  the table, and Edit.
- The Due badge turns red and says "Overdue since" once the day has
  passed.
- The grade choices are coloured when chosen: green, amber, red, grey.
- Pumping unit inspections asks for a from-month and a to-month.
- Pumping units due shows "Never inspected" under Last worst.
- Starting a new unit from the old one does not carry the unit sheave.

