# WellStrap Stage 14: Pumping units and their inspections

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 14. Where they disagree, this document is right for stage 14.

Mockups: `docs/mockups/stage-14/`.

## 1. Intent

A rod-pumped well has a machine standing over it: a pumping unit, its
gearbox, its counterweights, belts and a motor. WellStrap knows everything
below the wellhead and nothing above it. After stage 14 a well's page says
what unit and motor are on it, what stroke and speed it is set to, when it
was last looked at and what was found, and a foreman can list the units
that are due a look or were found in poor condition.

## 2. Goals, non-goals, anti-goals

**Goals**

- A pumping unit on a completion, with the date it was set and, when it
  is taken off, the date it left. A completion has one unit at a time and
  keeps the ones it had.
- The unit's facts: maker, type, designation, ratings, the stroke
  lengths it offers and the one in use, gear ratio, rotation, serial
  numbers, counterbalance and counterweights.
- The motor that drives it and the belts and sheaves between them.
- The speed the sheaves and gear ratio should give, beside the speed the
  last well test and the last inspection measured.
- Dated inspections of a unit: who looked, the stroke and speed measured,
  how it is running, a grade for each of twelve parts, and comments.
- An interval a tenant sets, from which a unit is "due".
- Three reports.

**Non-goals**

- Manufacturers' catalogues of units, gearboxes, cranks, weights and
  motors. A tenant types what is on the nameplate, and is offered what it
  has typed before.
- Billing for an inspection (rate, materials, mileage). A cost is a job
  cost on a well event (stage 10).
- Torque, counterbalance effect and rod-load arithmetic, dynamometer
  cards, and motor amp and volt readings.
- Other lift equipment: gas-lift, electric submersible pumps, plunger
  lift, compressors and surface pumps.
- Moving a unit between wells as one tracked asset with a history of
  where it has stood. A unit is a record on a completion.

**Anti-goals**

- An inspection must never change a well's status, its production or its
  allocation.
- A grade is what a person saw. Nothing is graded by the program.
- Nothing from the research data is carried in: no names, no models, no
  records.

## 3. What the study of the research data showed

- Nothing left in the research data has the weight of an earlier stage.
  Pumping unit inspections are 67 records on 31 wells over twenty years.
- Each record is one wide row of about 156 fields that mixes the unit's
  nameplate, the motor's, the day's measurements, condition grades and a
  bill. The same nameplate is typed again at every inspection.
- What people filled in: maker, torque, type, gear ratio, speed, motor
  maker and horsepower, sheave, belts, measured stroke, hand/off/auto,
  one or two bearing grades and the oil level.
- What they almost never filled in: counterweights, the stroke hole,
  measured amps and volts, air balance, and the bill.
- Catalogues of about a thousand unit models and several hundred
  gearboxes, cranks, weights and motors stand behind the form.
- Grades take three values.

So the research data's shape is a warning more than a model: one row that
is both the machine and the visit. WellStrap keeps the machine once and
the visits under it.

## 4. Decisions

| # | Decision | Chosen |
|---|---|---|
| 1 | What stage 14 is | The pumping unit and motor on a well, with dated inspections |
| 2 | How much of the inspection | The unit's facts, stroke in use, counterweights, the motor, twelve grades and comments. No billing, no catalogues |
| 3 | Where it lives | A **Pumping unit** tab on the well, one current unit for a completion with the earlier ones kept, inspections under it, and three reports |
| 4 | Pipe tally | Not in this stage |
| 5 | Compressors, surface pumps, job sheets, run time | Left unbuilt, and said so in the open items |

Further calls made in this design, each open to correction:

- **Machine and visit are two records.** The nameplate is typed once.
- **The unit belongs to a completion**, as strings and fluid levels do,
  because a dual well can have a unit for one zone only.
- **Typed text with suggestions** for maker, type and motor maker. No
  lists to set up before the first unit can be saved.
- **Three grades and "not checked"**: Good, Fair, Poor. A part left alone
  is not checked, which is different from good.
- **Twelve graded parts**, fixed: brake, base and tie-downs, structure
  and bolts, alignment and level, bridle and polished rod, saddle
  bearing, tail bearing, wrist pins, gearbox seals, gearbox oil, belts
  and sheaves, guards and ladder.
- **Due** is the last inspection plus the tenant's interval (twelve
  months to start). A unit never inspected is due from the day it was
  set.
- **Expected speed** is motor rpm times motor sheave, over unit sheave
  times gear ratio. It is shown only when all four are known, and never
  stored.

## 5. Approaches considered

1. **One wide inspection record carrying the nameplate**, as the research
   data has it. Simple to key from a paper form, but the nameplate is
   retyped at each visit, drifts between visits, and a well with no
   inspection has no unit at all. Rejected.
2. **A unit as an asset of its own**, set on and taken off wells, with
   its inspections travelling with it. Right for a yard full of units,
   and more than a tenant needs to say what stands on a well. It can be
   grown into later: the unit record is already separate from the well.
   Rejected for now.
3. **A unit on a completion, with inspections under it** (chosen). The
   nameplate once, the visits dated, and the earlier units kept when one
   is swapped.

## 6. The records

**Pumping unit** (a completion's, dated)

- Set on, and taken off (empty while it stands). Two units of one
  completion may not stand on the same day.
- Maker, type (conventional, air balanced and so on, typed), designation
  (as on the nameplate, for example C-228D-213-86).
- Peak torque (thousand inch-pounds), structure rating (hundred pounds),
  maximum stroke (inches); these are read off the designation when it has
  the usual three numbers and the fields are empty.
- Stroke lengths offered (up to six, inches), and the stroke in use,
  which is one of them when any are given.
- Gear ratio, rotation (clockwise, counter-clockwise, as seen with the
  wellhead to the right), counterbalance (crank, beam, air).
- Serial number, gearbox serial number, year built.
- Counterweights: up to four lines, one for each crank position (lead
  and lag, left and right): main weight, auxiliary weights, and distance
  from the end of the crank in inches. All typed text but the distance.
- Motor: kind (electric, gas engine), maker, horsepower, rpm, frame,
  serial number, motor sheave diameter.
- Drive: unit sheave diameter, number of belts, belt size.
- Comments.

**Inspection** (a unit's, dated)

- Date, inspected by, company.
- Measured: strokes per minute, stroke length.
- Running: hand, off or auto; percent run time when on a timer or
  controller.
- Twelve grades, each Good, Fair, Poor or not checked.
- Gear oil needs changing (yes or no), and comments.

One inspection of a unit for a date. An inspection's date lies within the
days its unit stood.

**Setting**: the inspection interval in months, 1 to 60, twelve to start.

## 7. What is worked out

- **Expected strokes per minute** as in section 4, to one decimal.
- **Last measured speed and stroke**: from the unit's last inspection, and
  from the completion's last well test that carries them, each with its
  date. Shown side by side; nothing is reconciled.
- **Due date**: last inspection plus the interval, or the set-on date
  plus the interval when there is none. **Overdue** when the due date is
  before today. A unit that has been taken off is never due.
- **Worst grade** of an inspection: Poor if any part is Poor, else Fair
  if any is Fair, else Good if any was graded, else none.

## 8. Who may do what

| Action | Permission |
|---|---|
| See a well's units and inspections | Wells, and access to the well |
| Add, change or delete a unit | Edit wells |
| Add or change an inspection | Edit wells, or Field entry |
| Delete an inspection | Edit wells |
| Set the interval | Setup |
| Run the reports | Reports |

A unit that has inspections is deleted with them, after being asked.
Access restrictions (stage 5) hold as for every well record.

## 9. The screens

- **Well, Pumping unit tab.** For each completion that has or had one:
  the unit that stands, as three cards (Unit, Motor and drive,
  Counterweights), a line of speeds (expected, last inspected, last
  tested), a Due badge, and the inspections newest first with the worst
  grade of each and the parts found Fair or Poor named. Earlier units
  are listed under it, closed, and open to their own inspections.
  A completion with no unit says so and offers **Add a pumping unit**.
- **Unit dialog.** In sections. Typing a designation with three numbers
  fills torque, structure and stroke when they are empty.
- **Swap.** **Take off** asks for the date; **Add a pumping unit** then
  starts from the old one's motor and drive if asked to.
- **Inspection dialog.** Date, who, measurements, running, then the
  twelve parts as rows of four choices, keyboard-first, with "Mark the
  rest Good". Made to be keyed on a phone at the well.
- **Setup, Pumping units.** The interval.

## 10. The reports

In the Wells group. Fifty reports in all.

- **Pumping units**: a line for each unit standing on the as-of date:
  well, maker and designation, stroke in use, gear ratio, motor and
  horsepower, expected speed, last inspection and its worst grade, due
  date.
- **Pumping unit inspections**: inspections in a date range: well, unit,
  who, measured speed and stroke, running, worst grade, the parts found
  Fair or Poor, comments. An option keeps only those with a Poor part.
- **Pumping units due**: units due on or before the as-of date, most
  overdue first, with days overdue, and units never inspected marked.

## 11. Demo data

**Add demo pumping units** gives about a third of the demo wells a unit
and motor from a short made-up list of makers and sizes, set on near the
well's first status date, with one to three inspections; a few have a
Fair or Poor part and a few are overdue. A full demo load includes them.

## 12. Upgrade

Two tables (units, inspections), with counterweights and stroke lengths
as columns of the unit. One setting. No new permission and no change to
a role. Nothing that exists is changed.

## 13. Tests that matter

- Two units of a completion cannot stand on the same day; taking one off
  and setting another the next day can.
- An inspection outside its unit's days is refused; a second on the same
  date is refused.
- The stroke in use must be one of the strokes offered when any are.
- The designation fills the three ratings only when they are empty, and
  only when it has the usual three numbers.
- Expected speed needs all four figures, and matches a hand-worked case.
- Due: from the last inspection, from the set-on date when there is none,
  never for a unit taken off; the interval is the tenant's.
- A field-entry user can add an inspection and cannot change the unit.
- A limited user sees no unit, inspection or report line of a well
  outside their access.
- Deleting a well or a completion takes its units and inspections.
- An inspection changes nothing in production, status or allocation.

## 14. Left to the builder

- How the twelve grades are stored.
- How suggestions for typed names are gathered.
- The layout of the tab for a well with several completions.
- The demo makers and sizes.

## 15. As built

Where the build differs from the sections above, this section and the
tests are right.

- **Deleting** a unit or an inspection removes it for good, as with a
  well's other detail records. To record that a unit left the well it is
  taken off, which keeps it.
- **A unit taken off is "earlier"** even when no other followed, so a
  completion can have no current unit.
- **Storage.** Counterweights are twelve columns on the unit (four
  positions of main, auxiliary and distance), stroke lengths one text
  column, and the twelve grades one twelve-digit column on the
  inspection.
- **Limits.** Torque and structure to 9,999, gear ratio to 999,
  horsepower and rpm to 9,999, sheaves and counterweight distance to 999,
  belts to 99, a stroke to 400 inches, strokes per minute to 99, year
  built from 1900 to next year.
- **Changing a unit's dates** is refused when an inspection would fall
  outside them, with the count of those that would.
- **The inspections report** takes a range of whole months, up to five
  years, because the report engine holds a range of days to 366 and
  inspections are a year apart.
- **The due report** leaves "Last inspected" empty for a unit never
  inspected and says "Never inspected" under "Last worst". The Pumping
  units report as of a past date shows the unit that stood then, with the
  inspections and due date it had then.
- **Suggestions** for typed names are what is on units and inspections of
  the wells the user can see.
- **The tab** leaves out facts nobody typed. An earlier unit can be
  opened and, with Edit wells, edited. Figures in the dialogs are text
  fields with a numeric keyboard.
- **Starting a new unit from the old one's motor and drive** carries the
  motor, its sheave and the belts. The unit sheave belongs to the unit
  and is not carried.
- **Demo data** is worked out from a well's place among the demo wells,
  with no random numbers: four made-up makers, five sizes, one unit in
  seven never inspected, one in six with a Fair part and one in twelve
  with a Poor one.

