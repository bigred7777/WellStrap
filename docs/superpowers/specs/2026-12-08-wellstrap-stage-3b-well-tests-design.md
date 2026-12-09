# WellStrap Stage 3B: Well tests and injection

**Status:** Approved by the owner on 2026-12-08.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines the
second half of its stage 3 and builds on
`2026-12-08-wellstrap-stage-3a-gauging-design.md`. Where they disagree, this
one wins.

## 1. Intent

After stage 3B a pumper who has tested wells can record what each one made,
and one who reads injection meters can enter the day's readings for every
injection well on a route in one sitting. An engineer opening a well sees its
test history and, for an injection well, what went into it day by day.

Stage 4 will share each battery's production among its wells by their latest
tests. This stage is where those tests come from, so a test must say plainly
whether it is to be used for that.

## 2. Goals, non-goals, anti-goals

**Goals**

- A well test per completion and date, entered as daily rates or as volumes
  over a number of hours, with the readings pumpers actually take.
- Each test carries a "use for allocation" mark.
- Injection meter readings per completion, product and date, with tubing and
  casing pressure, turned into stored daily volumes by the rule battery
  meters already use.
- Both can be entered for many wells at once (a sheet) and seen for one well
  (a tab).
- Closed periods hold for tests and injection as they do for gauging.
- Demo data gives the demo wells a year of tests and the injection wells 90
  days of readings.

**Non-goals**

- Allocating battery production to wells; downtime; decline curves and charts
  (stage 4).
- Run-time records (pump cycle settings, pump-off controllers).
- Injection permits, pressure limits and regulatory reports.
- Rarely used test readings (CO2 percent, drive frequency, pump intake
  pressure and temperature, wellhead temperature, pump-off cycles, pump fill).

**Anti-goals**

- A rate on screen with no way to tell whether it was typed or worked out
  from volumes.
- An injection figure spread over missed days that looks measured.
- A second, different rule for meters. Injection meters behave as battery
  meters do.

## 3. What the study of the research data showed

- A well test belongs to a completion and a date. Tests are weeks or months
  apart, not daily.
- Nearly every test is typed as rates: barrels of oil, barrels of water and
  MCF of gas per day. A few give the volumes measured and the hours the test
  ran; the rate is then volume ÷ hours × 24.
- On a test with volumes, gas injected during the test (gas lift) is taken off
  the gas measured, and the result is never below zero.
- The readings taken with a test, in order of use: pump strokes per minute,
  casing pressure, stroke length, tubing pressure, line pressure, choke.
- Most tests are marked for use in allocation; a few are marked not to be.
- Injection is a running meter total per completion and product, read daily
  about 96 times in 100, with tubing and casing pressure nearly always
  recorded. Volume is the reading less the last reading plus an adjustment.
  Almost all of it is water; some CO2 and gas.
- A meter replaced without an adjustment shows as a negative volume.

Nothing but these rules is taken from the research data.

## 4. Decisions

| # | Decision | Chosen |
|---|---|---|
| 1 | How a test is entered | Rates, or volumes with hours; with hours the rates are worked out |
| 2 | Readings on a test | Tubing, casing and line pressure, choke, strokes per minute, stroke length, comment |
| 3 | Gas injected during a test | Kept; taken off the gas volume; never below zero |
| 4 | Use for allocation | A mark on each test, on unless turned off |
| 5 | Where tests are entered | A Tests tab on the well; a test sheet per battery and day |
| 6 | Injection products | Fixed: water, gas, CO2, other |
| 7 | Injection volumes | Stored per day; a gap is shared equally and marked estimated |
| 8 | Where injection is entered | An Injection tab on the well; an injection sheet for a day, by route |
| 9 | Which completions appear | Tests: producing classes. Injection: injection classes. Anything already entered always shows |
| 10 | Closing | The closed-through date of the battery the completion flows to on that date |
| 11 | Permissions | Those of gauging: view, enter, close |
| 12 | Run time | Not in this stage |
| 13 | Demo data | Monthly tests for a year; 90 days of injection |
| 14 | Mockups | In `docs/mockups/stage-3b/`, with this design |

## 5. Approaches considered

**Well tests: rates only, volumes only, or either.** Rates only is what nearly
everyone types, but loses the measurement behind a short test. Volumes only
forces arithmetic on the many who are handed a rate by a test separator.
Either, with one stored rate, serves both, and the stored volumes and hours
show where a rate came from. Chosen: either.

**Injection volumes: worked out when read, or stored.** Working them out when
a screen asks is less to keep in step, but every list and every later report
would repeat the gap rule. Storing them, as stage 3A does for battery meters,
keeps one rule in one place and makes "does the stored figure match the
readings" a test. Chosen: stored, with the same rebuild check.

**Entry: on the well only, or sheets as well.** A well tab alone is enough for
tests, which are rare, but not for injection, which is daily across dozens of
wells. A sheet for each keeps the two the same to learn. Chosen: both, for
both.

## 6. Records

### Well test

One per completion and date.

| Field | Notes |
|---|---|
| Completion, Date | Not after today |
| Test hours | Empty when rates are typed. Above 0, at most 744 |
| Oil, water, gas volume | Only with test hours. Not negative |
| Gas injected | Only with test hours. Not negative |
| Oil, water, gas rate | Per day. Typed, or worked out. Not negative |
| Use for allocation | Yes unless turned off |
| Tubing, casing, line pressure | psi, whole numbers, optional |
| Choke | Text as written on the well (`24/64`), optional |
| Strokes per minute, stroke length | Optional; inches for the length |
| Comments | |

**Rule.** With test hours: rate = volume ÷ hours × 24, to the hundredth; a
product with no volume has no rate (stored as zero). Gas uses the gas volume
less gas injected, and zero when that is negative. Without test hours the
three rates are as typed and the volumes are empty. A test with neither hours
nor any rate is refused.

### Injection reading

One per completion, product and date.

| Field | Notes |
|---|---|
| Completion, Product, Date | Product: water, gas, CO2, other. Not after today |
| Reading | The meter's running total. Not negative |
| Adjustment | Added to the day's volume; a correction, or the make-good when a meter is replaced |
| Tubing, casing pressure | psi, optional |
| Comments | |

### Injection daily volume (stored, never typed)

Completion, product, date, volume, estimated, days covered. Worked out exactly
as a battery meter's day: the reading less the one before it plus the
adjustment; over a gap, equal shares each marked estimated; a first reading
gives its adjustment only. Rebuilding from the readings gives the same rows.

Units: barrels for water and other, MCF for gas and CO2.

## 7. Rules shared by both

- **Closed days.** If the completion flows to a battery on the entry's date
  and that battery is closed through that date or later, the entry changes
  only with the close permission. A completion with no battery is never
  closed.
- **Which completions are offered.** A sheet lists completions whose class on
  that date is producing (tests) or injection (injection), and any completion
  that already has an entry that day. A well's tab shows everything it has.
- **A sheet saves all its changed rows or none**, and refuses a save when the
  rows it was read from have changed since, as the gauging sheet does.
- **Tenants.** Every record belongs to one tenant and is invisible to others,
  on both tiers.

## 8. Screens

Mockups: `docs/mockups/stage-3b/`.

**Gauging** gains two more views beside the battery list: **Well tests** and
**Injection**.

- **Well tests, a battery and day.** Reached from the battery's entry sheet
  and from the Well tests view (which lists batteries with the number of
  wells and the date of the latest test). One row per producing completion:
  the well, its last test (date and rates), then today's cells: hours, oil,
  water, gas, gas injected, pressures, choke, strokes, stroke length, use for
  allocation, comment. With hours typed, the oil, water and gas cells are
  volumes and the rates show beside them as they are typed; without, they are
  rates. Keyboard as on the gauging sheet.
- **Injection, a day.** One row per injection completion and product, grouped
  by route: the last reading and its date, today's reading, adjustment, the
  volume as typed, tubing and casing pressure, comment. Filter by route and
  text. "est." where a volume is shared across missed days; red where
  negative.
- **Well, Tests tab.** The well's tests, newest first, with rates, readings,
  whether worked out from volumes, and whether used for allocation. Add, edit
  and delete in a dialog.
- **Well, Injection tab.** Shown for a well with an injection completion or
  any reading. Readings newest first with each day's volume and pressures;
  add (choosing the product), edit and delete in a dialog.

## 9. Permissions

`WellStrap.Gauging` to see, `.Enter` to add, change and delete on open days,
`.Close` to change closed days. The well tabs also need `WellStrap.Wells`, as
every well tab does.

## 10. Demo data

- Every producing demo completion gets a test about monthly for the twelve
  months before the load, rates falling gently, most typed as rates.
- Named cases on Mesa Verde Unit wells: tests entered as volumes over 6 and
  over 24 hours; a gas-lift well with gas injected; a test marked not for
  allocation with a comment saying why; a well tested twice in one week.
- Every injection demo completion gets 90 daily water readings with tubing
  and casing pressure. Named cases: a week missed; a meter replaced with the
  adjustment given; a meter replaced without one (a negative day, left for
  the user to find); one well also injecting CO2.
- An "Add demo tests and injection" button for tenants loaded earlier.

## 11. Testing

- The rate rule and the injection day rule as plain arithmetic tests with
  hand-worked numbers.
- Each record's refusals; closed-day behaviour with and without the close
  permission; which completions a sheet offers on a date.
- Stored injection volumes match a rebuild after a run of mixed saves.
- Sheets save all or nothing and refuse a stale save.
- Tenant isolation on both tiers.
- Screens: entering by rates and by volumes, live rates and volumes, refusals
  beside their cells, read-only when closed, estimates and negatives marked.

## 12. Left to the builder

File layout, the names of services and routes, how the Gauging views are
switched between, exact wording, and the generator's well choices beyond the
named cases.

## 13. As built

Where the build departed from the sections above:

- Sheets and the battery count list completions that are **active** on the
  date and of the right class, not every completion of that class; any
  completion with an entry that day is still shown. A shut-in or plugged
  well is entered from its own tab.
- Gas injected is planned for every gas-lift demo completion (about 3% of
  the oil wells) rather than for a named Mesa Verde Unit well: that lease
  has no gas-lift well.
- All four injection cases are on Mesa Verde Unit # 4, the lease's one
  injector, which therefore also carries the CO2 meter.
- A saved test's date, and a saved reading's date and product, are its
  identity and are not edited; it is deleted and added again.
- The injection sheet's version covers every reading of the day, so two
  people saving different routes for the same day can refuse each other
  once; the second reloads and saves.
- Deleting a well, a wellbore or a completion removes its well tests and its
  injection readings and volumes with it, as it removes its downhole
  records.
- On the sheets a well's name links to its tab only for a user who may open
  wells.
