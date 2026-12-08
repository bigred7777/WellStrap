# WellStrap Stage 3A: Battery gauging

**Status:** Draft for the owner's approval, 2026-12-08.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines the
first half of its stage 3. Where the two disagree, this one wins.

## 1. Intent

After stage 3A a pumper opens a battery for a day, types what was read at the
tanks and meters, records any load hauled, and sees the battery's oil, water
and gas for that day at once. An office user sees which batteries have been
gauged today and can close a period so its numbers stop moving.

The numbers have to be the ones an operator would get by hand from the same
readings. The rules are taken from the study of the research data; no row of
it is copied.

## 2. Goals, non-goals, anti-goals

**Goals**

- Each battery has tanks (with a barrels-per-inch factor or a dated strap
  table) and meters.
- For a battery and a day, a user enters tank gauges, meter readings, run
  tickets and direct volumes on one screen.
- Each day's tank volumes, meter volumes and battery production are worked
  out and stored when an entry is saved.
- A missed day never produces a false spike: the change is spread over the
  days missed and marked estimated.
- A period can be closed per battery.
- Demo data gives the 12 demo batteries tanks, meters and 90 days of entries.

**Non-goals**

- Well tests and injection readings (stage 3B).
- Allocating battery production to wells; month and year views (stage 4).
- Temperature and gravity correction to net volume; purchaser statements;
  regulatory reports.
- Working without a network connection.
- Compressors, surface pumps, run-time records.

**Anti-goals**

- A number on screen that cannot be traced to the readings behind it. Every
  daily figure shows its parts.
- An estimate that looks like a measurement.
- Stored results that disagree with the entries they came from.
- An entry sheet that needs a mouse.

## 3. What the study of the research data showed

- About four batteries in five are gauged at tanks; the rest have a day's
  oil, gas and water typed in directly.
- Most batteries have one to four tanks. Nearly all tanks use one
  barrels-per-inch factor; a few use a strap table, dated so a re-strapped
  tank keeps its history.
- A tank is gauged once a day in feet and inches, with barrels of water in
  the oil when there is any.
- Meters hold a running total. A day's volume is the reading less the last
  reading, plus an adjustment.
- A load hauled is recorded with opening and closing gauges or with barrels.
- Results are kept in summary tables refreshed when an entry changes. A
  change to one day also changes the next entered day.
- A little under 4% of daily tank volumes are estimates across missed days.

## 4. Approaches considered

| Decision | Options | Chosen | Why |
|---|---|---|---|
| Stage size | One stage; two | 3A battery gauging, 3B well tests and injection | Each ends with something usable; 3A alone is the size of 2A. |
| Results | Compute on read; store | Stored, recalculated in the save that changes an entry | Stage 4 reads months of days for many batteries. |
| How results are kept right | Database triggers; application code | A domain service called by every save | Testable, and the same on both database tiers. |
| Missed days | Spike; spread | Spread evenly, marked estimated, for every battery | A spike is wrong on the day and wrong the day after. |
| Batteries without tanks | A "method" switch; direct entry for any battery | Direct entry for any battery | One rule; a battery can have tanks and still need a correction. |
| Tank volume | Factor only; factor or strap table | Both | A strap table is what a purchaser pays on. |
| Run-ticket volume | Gross; net | Gross | As studied; net needs correction tables that are a stage of their own. |
| Entry screen | A form per record; one sheet per battery and day | One sheet | It is how the work is done: one stop, every reading. |

The owner chose these on 2026-12-08 ("go with your picks").

## 5. Data model

All records are tenant-owned and follow the stage 1B conventions (GUID keys,
audit fields, `Ws` table prefix). Volumes are barrels for liquids and MCF for
gas, to two decimals. Days are calendar dates with no time zone: the
"production day" is the date the pumper enters, as in the study.

### 5.1 Equipment (changed under the Setup permission)

**Battery** gains: `ClosedThrough` (date, optional), `Latitude`,
`Longitude`, `Comments`.

**Tank**

| Field | Notes |
|---|---|
| Battery, Name | Name unique in the battery ("1", "2", "Water") |
| Product | Oil, Water or Other. Other is gauged but counts toward nothing |
| NominalCapacity | Barrels, optional (210, 300, 400, 500...) |
| BarrelsPerInch | Required, above 0 |
| UsesStrapTable | When true and a table is in force, the table wins |
| IsActive, SortOrder, Comments | An inactive tank is left off new sheets |

**Strap table**: Tank, EffectiveDate (unique per tank), rows of
`Height` (inches, to a quarter), `Barrels`, `BarrelsPerInch`. Heights
ascending and unique; at least one row.

**Meter**

| Field | Notes |
|---|---|
| Battery, Name | Unique in the battery |
| Product | Oil, Water, Gas or Other |
| Counts | Counted, Deducted or NotCounted |
| MeterType | From a new setup list |
| IsActive, SortOrder, Comments | |

**New setup lists:** meter types, purchasers and transporters (one list),
run-ticket dispositions (seeded: Sale, Transfer, Skim, Disposal, Other).

Deleting a tank or meter with entries is refused; make it inactive instead.

### 5.2 Entries (changed under the Enter permission)

**Tank gauge**: Tank, Date (one per tank per day), `Height` in inches (feet,
inches and quarters on screen; 0 to 600), `WaterInOil` barrels (0 or more,
oil tanks only), `SealOff`, `SealOn`, `Comments`.

**Meter reading**: Meter, Date (one per meter per day), `Reading` (0 or
more), `Adjustment` (any sign, default 0), `Comments`.

**Run ticket**: Tank, Date, `TicketNumber` (unique per tank and date),
either `OpeningHeight` and `ClosingHeight` or `Barrels`; `Disposition`,
`PurchaserTransporter`, `BsAndW` (percent), `Gravity`, `Temperature`,
`SealOff`, `SealOn`, `Time`, `Comments`. Closing may not be above opening.

**Direct entry**: Battery, Date (one per battery per day), `Oil`, `Water`,
`Gas` (any sign), `Comments`. It is both the daily figure for a battery with
no tanks and a correction for one that has them.

No entry may be dated in the future. No entry may be added, changed or
deleted on or before the battery's `ClosedThrough` without the Close
permission.

### 5.3 Stored results (never typed)

**Tank daily volume**: Tank, Date, `Volume`, `WaterInOil`, `IsEstimated`,
`DaysCovered`.
**Meter daily volume**: Meter, Date, `Volume`, `IsEstimated`, `DaysCovered`.
**Battery daily production**: Battery, Date, `Oil`, `Water`, `Gas`, and
the parts of each: stock at end of day, stock at end of the previous day,
meters, run tickets, direct entry; `IsOilEstimated`, `IsWaterEstimated`,
`IsGasEstimated`.

## 6. Calculations

All in one domain service, `GaugingCalculator`, with the arithmetic in pure
functions.

**Tank barrels from a height**

- No strap table in force on that date: `height x BarrelsPerInch`.
- With one (the latest with `EffectiveDate` on or before the date): take the
  lowest row whose height is at or above the gauge;
  `row.Barrels - (row.Height - height) x row.BarrelsPerInch`. Above the top
  row: `top.Barrels + (height - top.Height) x top.BarrelsPerInch`.

**Tank daily volume.** On a gauged day: the barrels at that height. Between
two gauged days more than a day apart, each missed day gets a straight-line
value between them, `IsEstimated`, and the later gauged day carries
`DaysCovered` = the gap. Days after the last gauge have no row.

**Meter daily volume.** `reading - previous reading + adjustment`, where
the previous reading is the latest earlier one. When that is more than a day
back the volume is divided evenly over the days since, each marked estimated.
A meter's first reading gives a volume of its adjustment only.

**Run-ticket barrels.** The typed barrels, or barrels at the opening height
less barrels at the closing height, from the tank's table on the ticket date.

**Battery daily production** for a date:

```
oil stock   = sum over oil tanks of (volume - water in oil)
water stock = sum over water tanks of volume + sum over oil tanks of water in oil

Oil   = counted oil meters - deducted oil meters
        + oil stock today - oil stock yesterday
        + oil run tickets + direct oil
Water = the same with water
Gas   = counted gas meters - deducted gas meters + direct gas
```

- A tank with no volume row on either day contributes nothing to the change
  (a new tank's first gauge is opening stock, not production).
- A product's figure is estimated when any part of it is.
- A battery day with no entry and no estimated part has no row.
- Negative results are stored and shown as they are; the sheet flags them.

**What a save recalculates.** The entry's own day, every estimated day up to
the next entered day for that tank or meter, that next day, and the battery
production for all of those days plus the day after each (its "yesterday"
moved). Changing a tank's factor or strap table recalculates that tank from
the change's effective date, skipping closed days. Everything happens in the
transaction of the save.

A maintenance action, "Recalculate this battery", rebuilds all stored results
for a battery from its entries. A test proves that rebuilding never changes
anything after ordinary saves.

## 7. Screens

**Gauging** (new main menu item): the batteries for a chosen date, grouped by
route when routes are set, each showing done, partly done or not started, and
its oil, water and gas when there is any. Filter by route and by text.
Arrow keys move between dates.

**Entry sheet** `/gauging/{batteryId}/{date}`:

- **Tanks:** a row per active tank: yesterday's gauge and barrels, today's
  feet, inches and quarters, water in oil, barrels (as typed), seals,
  comment. "Same as yesterday" fills the row.
- **Meters:** a row per active meter: last reading and its date, today's
  reading, adjustment, the day's volume.
- **Run tickets:** rows added as needed.
- **Direct entry:** oil, water, gas, comment.
- **The day:** oil, water and gas with their parts laid out as the sum they
  are, updated as the user types and confirmed from the server on save.
  Estimated figures are marked "est."; a negative figure is flagged.
- Tab and Enter move through every cell in reading order. One Save for the
  sheet; saving sends only what changed. Previous day and next day keep the
  battery. Leaving with unsaved changes asks first.
- A closed day is read-only, with a note saying it is closed and through
  when.
- Narrow screens stack the sections; every field stays reachable.

**Battery equipment** (Setup, Batteries, then a battery): its tanks, strap
tables, meters and "closed through", with add, edit and inactivate.
The strap-table dialog takes rows pasted from a spreadsheet.

**Setup, Lists** gains the three new lists.

**Permissions**

| Permission | Allows |
|---|---|
| `WellStrap.Gauging` | See the battery list and sheets |
| `WellStrap.Gauging.Enter` | Add, change and delete entries on open days |
| `WellStrap.Gauging.Close` | Set "closed through"; change entries on closed days; recalculate a battery |
| `WellStrap.Setup` (existing) | Tanks, strap tables, meters, lists |

## 8. Demo data

Added to the demo loader and, for tenants that already have demo wells, by
"Add demo gauging" on the Demo data page (same pattern as stage 2A).

- The 12 demo batteries get one to four oil tanks and often a water tank,
  sized from the common capacities; most get a gas meter, some an oil or
  water meter.
- 90 days of entries ending the day before the load, with production sized
  from each battery's active wells so stage 4's allocation has something
  believable to divide.
- Named cases on the first batteries: a tank on a strap table that was
  re-strapped mid-period; a battery with direct entry and no tanks; two
  missed days in a row; a meter replaced (reading drops, adjustment makes it
  good); a tank with water in the oil; a hauled load every few days; a day
  with two tickets; a battery closed through the end of last month.
- Deterministic, and it leaves existing demo wells and their detail alone.

## 9. Tests

- **Pure calculations:** tank barrels by factor and by strap table (at a
  row, between rows, below the first, above the top, a table that starts
  later than the gauge); meter volumes including a gap and a first reading;
  ticket barrels; battery production from hand-worked examples for each
  product, including deducted meters, water in oil, a new tank, and a
  negative day.
- **Recalculation:** adding, changing and deleting an entry in the middle of
  a run changes exactly the days it should; a gap fills with estimates and
  un-fills when the missing gauge is entered; changing a factor or strap
  table recalculates from its date; rebuild equals incremental.
- **Rules:** one gauge per tank per day; no future dates; closed periods;
  ticket needs heights or barrels; deletes refused when entries exist;
  permissions; tenant isolation on both tiers; routes pinned.
- **Screens:** the sheet's keyboard order, live totals matching the server's,
  "same as yesterday", unsaved-changes guard, closed day read-only, the
  battery list states, equipment dialogs including the pasted strap table.
- **Demo data:** deterministic; every stored result equals a rebuild; each
  named case is present.
- **By eye:** first-run guide step 12.

## 10. Changes to the parent design

Stage 3 becomes **3A Battery gauging** and **3B Well tests and injection**.
The open item about unread triggers is closed for this area: they refresh
summary tables, which section 6 replaces.

## 11. Left to the builder

- Table and index names; how the sheet's save is shaped as one request.
- The look of the sheet within the app's style.
- How pasted strap-table rows are parsed (tabs or commas; feet-and-inches or
  inches).

## 12. Calls made by the builder, for the owner to correct

- The production day is the date entered; there is no gauge time and no
  7 a.m. cut-off.
- Height is stored in inches to a quarter inch. The study showed finer
  fractions are not used.
- A tank's first gauge is treated as opening stock, not as that day's
  production.
- A meter's first reading gives no volume. The first day's volume, if
  wanted, is typed as the adjustment.
- Estimated days are shared evenly, not weighted by anything.
- Negative production is allowed and flagged, never blocked or zeroed.
- Purchasers and transporters are one list.
- "Other" tanks and meters (chemical, CO2, power) can be gauged and read but
  do not count toward oil, water or gas.
