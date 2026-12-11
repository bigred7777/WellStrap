# WellStrap Stage 13: The monthly regulatory production report

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 13. Where they disagree, this document is right for stage 13.

Mockups: `docs/mockups/stage-13/`.

## 1. Intent

Each month an operator tells its regulator, lease by lease and gas well by
gas well, what was produced and where it went: sold by truck or pipeline,
used on the lease, flared, still in the tanks. WellStrap has every figure
that statement needs and no way to put them together. After stage 13
someone picks a month and gets, for each regulatory ID, oil and gas
production, each disposition under its code, and opening and closing
stock that balance, on screen, on paper, in a workbook and as a plain
file, with a list of what would make the month wrong before it is sent.

## 2. Goals, non-goals, anti-goals

**Goals**

- A tenant list of disposition codes for oil and for gas, with a common
  set to start from.
- A code on each meter type (one for oil, one for gas) and on each run
  ticket disposition, and one code for each product marked as where
  direct-entry volumes go.
- A regulatory district on a lease and a commingle permit number on a
  battery.
- A month's statement by regulatory ID and battery: production,
  dispositions by code, and for oil opening and closing stock, in which
  opening plus production less dispositions is closing, exactly.
- A page for the month that says what is not ready: days not closed,
  volumes with no code, production with no regulatory ID, days not
  allocated.
- Three reports and a plain file with one line for each ID and battery.

**Non-goals**

- Any agency's own upload format, form number or validation. The file is
  plain and its columns are WellStrap's.
- Filing status, corrected reports, remarks per code, operator numbers
  and agent contacts.
- Water. The statement is oil and gas.
- Prices, revenue and taxes.
- Pipe tally, pumping-unit inspections and user-defined job sheets.

**Anti-goals**

- A statement that does not balance without saying why.
- A volume left out because nobody gave its source a code. It is shown
  under "No code".
- Production left out because a completion has no regulatory ID. It is
  shown under "No regulatory ID".
- A figure that disagrees with the production reports for the same month.
- A limited user's statement including a well outside their access, or
  hiding that it is partial.
- Rounding each day and adding the rounded days.

## 3. What the study of the research data showed

The research data has one such report, built for one state and not
finished. A line is a month, a battery and a regulatory ID, which sits on
the completion and is often shared by several. Production is allocated
oil and gas for the month, rounded to whole units at the end.
Dispositions are numbered codes, ten for gas and thirteen for liquid. A
disposition comes from a battery meter through a code on its meter type,
from a run ticket through a code on its ticket disposition, or from a
direct-entry volume, which is sent to one fixed code for each product. A
battery's disposition for a day is shared to an ID by that ID's share of
the day's allocation. The line also carries a district looked up from the
county and the battery's commingle permit number. Ending storage was
never built, lease type is guessed from the length of the ID, and very
few tickets carry a disposition at all.

WellStrap already keeps a regulatory ID on a lease, a well and a
completion, meter types, ticket dispositions, and each battery day's
stock, meters, tickets and direct entry.

## 4. Decisions

Agreed before this document was written:

1. Stage 13 is the monthly production and disposition report by
   regulatory ID.
2. The ID is the completion's, else the well's, else the lease's;
   production with none is listed, not dropped.
3. Disposition codes are a Setup list; meter types and ticket
   dispositions are given codes.
4. Direct-entry volumes go to a chosen code for each product.
5. A battery's dispositions are shared by the ID's share of that day's
   allocation of the same product.
6. Oil stock, opening and closing, is on the statement.
7. Oil or gas comes from the completion's class, not the ID's length.
8. A district on the lease and a commingle permit on the battery.
9. A report group, and a plain file.
10. A month with open days is reported, with a note.
11. No filing status, corrections or agent contacts.
12. No new permission.
13. Demo data from one button.
14. Mockups in `docs/mockups/stage-13/`.

Calls made while writing this, which approval of this document covers:

- **Stock is shared day by day, so every line balances.** A line's
  opening stock is the battery's opening stock shared by the line's share
  of the month's oil. Each day's change in the battery's stock is shared
  like that day's dispositions. Closing is opening plus those changes.
  The lines of a battery then add up to the battery's own closing stock,
  and no "difference" column is needed.
- **Every counted meter is a disposition, signed as it counts.** A meter
  that adds to production is where that oil or gas went; a deducted meter
  is entered as a negative under its own code. That is what makes
  production less dispositions equal the stock change.
- **The class is shown by name.** A class is a name the tenant chose, so
  the statement shows the class of the line's completions, or "Mixed",
  rather than deciding oil or gas itself.
- **Three table reports and a month page.** The report engine draws one
  table with fixed columns, and the codes are the tenant's own. So the
  two statements give dispositions as one total with a "No code" column,
  a third report lists each code on its own line, and the file has a
  column for every active code.
- **The direct-entry code is a mark on a code**, one for each product,
  not a separate setting.

## 5. Approaches considered

**A. Work the statement out from what is stored, when asked (chosen).**
Battery days, meter volumes, tickets, direct entry and allocations are
all stored already. The statement is a reading of them through one rule
class, like the production reports. Nothing new is stored but the codes,
so a correction to a gauge or a code shows the next time it is run.

**B. Store a statement for each month when the month is closed.** Gives a
record of what was sent, and corrections against it. It needs a filing
workflow this stage has ruled out, and a stored copy can disagree with
the production reports.

**C. A fixed set of codes in the program.** Simpler to build and matches
one regulator. A tenant in another state could not use it.

## 6. The records

**DispositionCode**, a tenant list: `Product` (oil or gas), `Code` (1 to 4
characters, unique for the product), `Name` (60), `IsActive`, `SortOrder`,
and `TakesDirectEntry` (at most one active code for a product).

New tenants get, for oil: 0 Pipeline, 1 Truck, 3 Tank cleaning,
4 Circulating, 5 Lost, 6 Sedimentation, 71 Operator change, 72 Road oil,
73 Lease use, 74 Lost to formation, 75 Other, 8 Skim; truck takes direct
entry. For gas: 1 Lease or field fuel, 2 Transmission line, 3 Processing
plant, 5 Gas lift, 6 Pressure maintenance, 7 Carbon black, 8 Underground
storage, 10 Flared, 11 Vented; processing plant takes direct entry.

**ListItem** gains `OilDispositionCodeId` and `GasDispositionCodeId`. A
meter type uses both, for its oil meters and its gas meters. A run ticket
disposition uses the oil one. Other lists ignore them.

**Lease** gains `RegulatoryDistrict` (10). **Battery** gains
`ComminglePermit` (20).

A code in use on a list item cannot be deleted, only made inactive; an
inactive code still reports the volumes that carry it.

## 7. The arithmetic

All of it is in one rule class, working from a battery's stored days.

- **A line** is a month, a battery and a regulatory ID. A completion's ID
  is its own, else its well's, else its lease's, trimmed; none at all is
  the line "No regulatory ID".
- **Production** of a line is the allocated oil, and the allocated gas, of
  its completions on that battery over the days of the month.
- **A battery day's dispositions.** Oil: each counted or deducted oil
  meter's volume (deducted as a negative) under its meter type's oil
  code; each run ticket from an oil tank under its disposition's code;
  direct-entry oil under the code that takes it. Gas: each counted or
  deducted gas meter under its type's gas code; direct-entry gas under
  the code that takes it. A meter with no type, a type or disposition
  with no code, a ticket with no disposition, and direct entry when no
  code takes it, all go under "No code".
- **A day's stock change** is the battery's oil stock that day less its
  stock the day before, as the battery day already has it.
- **Sharing.** A line's share of a day is the sum of its completions' oil
  shares (for oil dispositions and stock change) or gas shares (for gas).
  A day the battery has figures for and no allocation is not shared: its
  dispositions and stock change go to a line "Not allocated" for that
  battery, so the battery still adds up.
- **Opening stock** of the battery is its oil stock on the last day
  before the month that has any. A line's opening stock is that times the
  line's share of the month's allocated oil; if the battery allocated no
  oil in the month, it all goes to "Not allocated".
- **Closing stock** of a line is its opening stock plus its shared stock
  changes. So opening plus production less dispositions (coded and not)
  equals closing for every line, and the lines of a battery add to the
  battery's stock at the end of the month.
- **Rounding.** Everything is carried unrounded and rounded to whole
  barrels or MCF where it is shown, halves away from zero. A total is the
  rounding of the sum, so it can differ by one from the sum of the
  rounded lines; the page says so.
- **Access.** A limited user's statement holds only the lines whose
  completions they can see, and a note says it is partial. "Not
  allocated" lines are shown only to a user who can see every completion
  of the battery.

## 8. Who may do what

- The month page, the three reports and the file need Reports and
  Production.
- The disposition codes page, and giving a list item a code, need Setup.
- A lease's district and a battery's permit are changed by whoever may
  change the lease and the battery today.
- No new permission, and no change to a role.

## 9. The screens

**Setup, Disposition codes.** Two tables, oil and gas: code, name, a mark
for the one that takes direct entry, active or not. Add, edit, delete.

**Setup, Meter types** and **Run ticket dispositions.** Each row shows its
codes; the edit dialog has an oil code and a gas code picker for a meter
type, and one picker for a ticket disposition.

**Lease and battery dialogs.** Regulatory district; commingle permit.

**Reports, Regulatory month** (`/reports/regulatory`). Pick a month and,
optionally, an operator. The page shows:

- *Ready or not*: days of the month not closed, by battery; oil and gas
  with no code, by source, each linking to where the code is set;
  production with no regulatory ID, by well; battery days not allocated.
  Each is a count that opens its list. None blocks anything.
- *The month*: a line for each ID and battery with oil opening,
  production, dispositions, closing, and gas production and
  dispositions, and totals.
- Links to the three reports for that month, and **Download file**.

## 10. The reports and the file

A new group, Regulatory. Each takes a month and the usual filters.

- **Monthly oil statement** (`regulatory-oil`): district, regulatory ID,
  lease, class, battery, commingle permit, opening stock, production,
  dispositions, no code, closing stock.
- **Monthly gas statement** (`regulatory-gas`): district, regulatory ID,
  lease, class, battery, production, dispositions, no code.
- **Dispositions by code** (`regulatory-dispositions`): regulatory ID,
  battery, product, code, name, from meters, from tickets, from direct
  entry, total. One line for each code a line used, and one for "No
  code".

Each carries the notes of the month page as report notes.

**The file** is comma-separated, one line for each ID and battery: month,
district, regulatory ID, lease, class, battery, commingle permit, oil
opening stock, oil production, a column for each active oil code, oil no
code, oil closing stock, gas production, a column for each active gas
code, gas no code. Whole numbers. Its first line names the columns, a
code's column as "Oil 1 Truck". "No regulatory ID" and "Not allocated"
lines are in it, named so.

That makes forty-seven reports.

## 11. Demo data

"Add demo regulatory setup" on the Demo data page gives the demo meter
types and ticket dispositions their codes, gives demo leases a district
and demo batteries with more than one lease a commingle permit, and gives
a regulatory ID to demo leases that have none. It leaves one ticket
disposition without a code on purpose, so the month page has something
to show. Everything is generated. A second press changes nothing that is
already set.

## 12. Upgrade

One migration adds the codes table and four columns. Existing tenants get
the common codes from the data seeder on their next migration run; their
meter types and ticket dispositions have no code until someone gives them
one, and until then their volumes are reported under "No code". Nothing
existing changes value.

## 13. Tests that matter

- A battery month with tank stock, a counted oil meter, a deducted meter,
  tickets and direct entry: every line balances and the lines add to the
  battery's closing stock.
- Sharing by day when shares change mid-month, and a day with no
  allocation going to "Not allocated".
- The ID falling back from completion to well to lease, and none.
- A ticket with no disposition, a type with no code, an inactive code.
- Production and dispositions agreeing with the battery and well
  production reports for the same month.
- Rounding only at the end.
- A limited user: only their lines, a partial note, no "Not allocated".
- At most one code takes direct entry for a product; a code in use cannot
  be deleted.
- The file's columns follow the active codes, and its figures the report.

## 14. Left to the builder

- How the statement is read efficiently for many batteries.
- The month page's layout for long lists.
- Whether the file is produced by the report service or its own.
- The demo button's choice of codes.

## 15. As built

Where the build differs from the sections above, this section and the
tests are right.

- **Closing stock** of a line is its opening stock plus its production
  less everything that left. When the stored days agree with each other
  this is the same figure as opening stock plus shared stock changes. When
  they do not, the difference is on the battery's "Not allocated" line and
  every other line still balances exactly.
- **"Not allocated"** also takes the last fraction of rounded shares, and
  is left out when nothing in it would show as a whole unit. Its closing
  stock can be negative: opening stock is shared by allocated oil, so the
  unallocated days start from nothing.
- **Opening stock** of a battery is what its first stored day of the month
  started from. Only a month with no stored day opens from the stock the
  last earlier day ended with. A tank's first gauge is not in that day's
  stock, so the wording of section 7 would have opened a tank first gauged
  on the eve of the month at zero.
- **Codes on the page and in the file** are the active codes and any
  inactive code the month used, so an inactive code's volume still has a
  column.
- **A no-code volume says why:** the meter has no type, the type has no
  code, the ticket has no disposition, the disposition has no code, or no
  code takes direct entry. The page links each to where it is put right.
- **Days not closed** counts only batteries with something stored in the
  month, and stops at today.
- **Access.** Every battery of the operator is read, seen or not, because
  a well a user can see may flow to a battery they cannot. Lines are held
  to the completions the user can see. What is said of a battery as a
  whole (its days, its no-code volumes, its "Not allocated" line) is said
  only for batteries they can see.
- **A line's label** is the lease when the ID is the lease's own, the well
  when one well carries it, the lease when several wells of one lease
  share it, and otherwise "Several leases". Class is the completions'
  class on the last day of the month.
- **The reports** take a range of months and give a statement for each
  under the month's name, since the report engine has no one-month date.
  They take the operator filter only. Stock columns are not totalled,
  because a total would add levels of different months and batteries.
  A line with no oil figure is left out of the oil statement and one with
  no gas figure out of the gas statement. Their rows name no single well,
  so they are checked for access by their own test.
- **The month page** has one card for oil and gas with no code, opens on
  last month, and applies the pickers on Show.
- **Saving a list entry keeps what it is sent:** a meter type saved with
  no codes loses them. The battery's own page carries the commingle
  permit so that an edit there does not clear it.
- **Demo data.** The demo meter types name how a meter measures, so each
  gets Pipeline for oil and Transmission line for gas. Sale and Transfer
  are Truck, Skim is Skim, Disposal is Tank cleaning, Other has no code.
  The set-up fills only what is empty and has no "already loaded"
  refusal. The demo month shows a real "Not allocated" line, because the
  demo leaves ten days of one battery unallocated.

