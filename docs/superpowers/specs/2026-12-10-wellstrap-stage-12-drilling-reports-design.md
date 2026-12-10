# WellStrap Stage 12: Daily drilling reports

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 12. Where they disagree, this document is right for stage 12.

Mockups: `docs/mockups/stage-12/`.

## 1. Intent

WellStrap records a well from its first production onward. It has nowhere
to put the days before that: the rig on location, how deep it got each
day, what the hours went on, the mud, the bits and what it all cost. After
stage 12 a drilling job is a well event with one report for each day, each
report has a time log whose hours add up by themselves, the job keeps a
bit record, and the job's costs and AFE work exactly as they do for a
workover. The day's page prints as the morning report.

## 2. Goals, non-goals, anti-goals

**Goals**

- A fourth event category, Drilling, with the wellbore being drilled, the
  rig, the supervisor and a proposed depth.
- For each day of a drilling job: depth, true vertical depth, present
  operations, a start time, a short mud check and long comments.
- A time log for the day: lines with an end time, an operation, a
  description and an optional depth. Hours are worked out, never typed.
- A tenant list of drilling operations in Setup.
- A bit record for the job, with what each bit did each day and its
  cumulative hours, feet and feet per hour.
- Stage 10's costs on a drilling job, grouped by four drilling classes and
  with a running total by day.
- Spud date, the date total depth was reached and proposed depth on a
  wellbore.
- A depth against days chart on the job, a printable day page and three
  reports, making forty-four.

**Non-goals**

- Bottom-hole assemblies, drill string, bit jets and dull grading, pump
  hydraulics, gas readings, crew counts, fuel, drilling line and BOP test
  dates.
- Mud products as their own table: a mud product is a cost line.
- Recurring costs and non-productive time.
- A casing summary on the job: strings (stage 2A) hold casing.
- Tying survey stations to a report day.
- A new permission, and drilling entry for the field-entry role.
- Run time, pumping-unit inspections and user-defined job sheets.

**Anti-goals**

- Hours typed by hand that disagree with the times beside them.
- A time log longer than twenty-four hours, or with lines out of order.
- A drilling job that takes a share of production away from a well, or
  shows as down time.
- A cost amount reaching someone without Job costs, on the day page, in
  print or in a report.
- A limited user seeing a drilling job of a well outside their access.
- A workover's page changing in any way.

## 3. What the study of the research data showed

Drilling reports are the largest area not yet built, and still modest: a
few hundred daily reports over a few dozen wells. A report is numbered
from one within its well and has a date and a start time, nearly always
six in the morning. The figures people fill in are depth and true vertical
depth, present operations, the rig, mud weight, viscosity and mud type,
and pump strokes; most of the other hundred-odd columns are empty. The
time log is about eight lines a day, each an end time, an operation from a
short list, a description and sometimes a depth, and a line's hours are
its end time less the end time before it, or less the report's start for
the first line. Costs are whole-dollar lines with a category, a service
company and an invoice number, in four classes, with a running total to
each report. Mud products are a product, units and a cost. Bits have a
number, a depth in and out, a make, a type and a serial number, and each
day a bit ran has hours, feet, weight on bit and rotary speed, summed
across days. Bottom-hole assemblies, jets and grading exist and are little
used. A header has a spud date on many wells and little else.

Run time, which looked like the largest area, is in effect empty.

## 4. Decisions

Agreed before this document was written:

1. Stage 12 is daily drilling reports. Run time, pumping-unit inspections
   and user-defined job sheets stay out.
2. A drilling job is a well event with a new category, and each report is
   one of its days.
3. A day carries depth, true vertical depth, present operations, start
   time, a short mud check and comments.
4. Time-log hours are worked out. Operations are a Setup list.
5. Costs are stage 10's, with four drilling classes on expense items and a
   running total. Mud products are cost lines.
6. Bits with daily figures, without jets or grading.
7. No bottom-hole assemblies.
8. Spud date, TD date and proposed depth on the wellbore.
9. Three reports.
10. No new permission.
11. Demo data from one button.
12. Mockups in `docs/mockups/stage-12/`.

Calls made while writing this, which approval of this document covers:

- **The morning report is the day page, printed.** The report engine draws
  one table, and a morning report is five blocks. The day page has a print
  layout instead, and the three reports are tables: Drilling days, Drilling
  time by operation and Bit record.
- **Days against depth is a chart on the job's page**, with the same
  figures as a table in the Drilling days report.
- **Rig, supervisor, wellbore and proposed depth are on the job**, not
  repeated on every day.
- **A drilling job has no down time and no failure fields.** They are
  hidden for the Drilling category and refused if sent.
- **A report's number is not stored.** It is the day's place among the
  job's days in date order.
- **The day's hours come from the time log** once it has a line.

## 5. Approaches considered

**A. A drilling job is a well event (chosen).** Days, the narrative, costs,
the AFE, access rules, the cost permission, the Events tab and the cost
reports are already there. Drilling adds records beside the event and the
day; nothing existing changes shape. The cost is that an event of the
Drilling category needs a few rules of its own.

**B. A separate drilling module.** Its own job, day and cost tables and its
own pages. Cleaner in isolation, but costs and AFE would exist twice and
the cost reports would have to read both.

**C. User-defined job sheets.** Let a tenant define the fields. Flexible,
but hours, cumulative bit figures and the depth chart need known fields,
and the research data shows the defined sheets were hardly used.

## 6. The records

**WellEventCategory** gains `Drilling = 4`.

**DrillingJob**, one for a Drilling event, removed with it:
`WellEventId`, `WellboreId` (required, a wellbore of the event's well),
`Rig` (40), `Supervisor` (80), `ProposedDepth` (feet, 0 to 40,000, one
decimal). The rig contractor is the event's existing Contractor.

**DrillingDay**, at most one for a day of a Drilling event, removed with the
day: `WellEventDayId`, `StartTime` (default 06:00), `Depth`,
`TrueVerticalDepth` (feet, 0 to 40,000, one decimal), `PresentOperations`
(255), `MudType` (40), `MudWeight` (lb/gal, 0 to 25, two decimals),
`Viscosity` (s/qt, 0 to 300), `PlasticViscosity`, `YieldPoint` (0 to 200),
`WaterLoss` (mL, 0 to 100, one decimal), `Chlorides` (mg/L, 0 to 300,000),
`Solids` (percent, 0 to 100, one decimal), `Comments` (4,000). All but the
start time are optional. The day's existing Narrative is the day's summary.

**DrillingTimeLine**, on a drilling day: `EndMinutes` (minutes after the
day's start, 1 to 1,440), `DrillingOperationId`, `Description` (255),
`Depth` (optional).

**DrillingOperation**, a tenant list: `Name` (60, unique), `Code` (10),
`IsActive`, `SortOrder`. New tenants get about twenty: Rig up and rig
down, Drilling, Sliding, Reaming, Circulating, Tripping, Surveying, Rig
service, Rig repair, Running casing, Cementing, Waiting on cement, Nipple
up BOP, Testing BOP, Logging, Coring, Fishing, Well control, Waiting on
orders, Waiting on weather, Other. One in use cannot be deleted, only made
inactive.

**DrillBit**, on a drilling job: `Number` (1 to 99, unique in the job),
`Size` (inches, 0 to 40, three decimals), `Make` (40), `Type` (40),
`SerialNumber` (40), `DepthIn`, `DepthOut`, `Comments` (255).

**BitRun**, one for a bit and a drilling day: `Hours` (0 to 24, one
decimal), `Feet` (0 to 10,000, one decimal), `WeightOnBit` (thousand
pounds, 0 to 200), `RotaryRpm`, `MotorRpm` (0 to 1,000).

**ExpenseItem** gains an optional `DrillingClass`: Intangible drilling,
Tangible drilling, Intangible completion, Tangible completion.

**Wellbore** gains `SpudDate`, `TotalDepthDate` and `ProposedDepth`.

## 7. The arithmetic and the rules

- **Time log.** Someone types an end time as a clock time. Lines are kept
  in the order of their end. Going down the list from the day's start, an
  end time at or before the one above it is the next morning; this may
  happen once. A line whose end falls more than twenty-four hours after
  the start is refused, and so are two lines ending at the same time. A
  line's hours are its end less the end above it, or less the start for
  the first line, to the quarter hour as entered. The day's hours are the
  last line's end less the start, and are written to the day's Hours.
  Changing the start time moves nothing: end times stay as clock times,
  and the change is refused if it would put a line out of the day.
- **Made today.** A day's depth less the depth of the job's day before it;
  blank when either is blank; the first day uses the job's first bit's
  depth in when there is one, otherwise blank. A negative figure is shown
  as it is (a plug-back or a sidetrack).
- **Day number.** One for the job's earliest day, counting days in date
  order. "Days from spud" on the chart is the day's date less the
  wellbore's spud date, or less the job's first day when there is no spud
  date.
- **Bits.** A bit's hours and feet are the sums of its runs. Feet per hour
  is feet over hours to one decimal, blank when hours are zero. Depth out
  may not be less than depth in. When both depths are given and the runs'
  feet differ from depth out less depth in, the bit record shows both and
  says so; it is not refused.
- **Costs.** A day's cost to date is the sum of the job's cost lines on
  that day and every earlier day. Costs by class are sums over the cost
  lines' expense items; items with no class are shown as "No class".
- **Category.** An event cannot be changed to or from Drilling once it has
  a drilling day, a time-log line or a bit. A Drilling event with a down
  time, a back-on time, a reason or a failure field is refused.
  Allocation and the downtime reports never see a Drilling event.
- **Removal.** Removing a day removes its drilling day, time log and bit
  runs, after the same confirmation as stage 10's costs. Removing the job,
  the well or the wellbore removes everything under it.

Errors are `WellStrap:Drilling:` followed by: `WellboreRequired`,
`UnknownWellbore`, `NotADrillingEvent`, `DownTimeNotAllowed`,
`CategoryFixed`, `OutOfRange`, `TooFine`, `SameEndTime`, `PastTheDay`,
`UnknownOperation`, `InactiveOperation`, `DuplicateOperationName`,
`OperationInUse`, `DuplicateBitNumber`, `OutBeforeIn`, `BitAlreadyRanThatDay`.

## 8. Who may do what

- Seeing a drilling job, its days, time log and bits needs Wells, and the
  well must be within the user's access.
- Changing any of them needs Edit wells.
- Field entry cannot create or change a Drilling event.
- Cost amounts, the AFE, costs by class and cost to date need Job costs,
  and changing them needs Edit job costs, as in stage 10. Without Job
  costs the day page and its print carry no amounts at all.
- The drilling operations list needs Setup.
- The three reports need Reports and Wells. None carries an amount.

## 9. The screens

**Event dialog.** Category gains Drilling. Choosing it shows Wellbore (the
well's only wellbore is chosen already), Rig, Supervisor and Proposed
depth, and hides down time, back on, reason and the failure fields.
Expense class starts at Capital.

**A drilling job's page** (the event page, for the Drilling category).
The facts at the top, then:

- *Daily reports*: one line a day with its number, date, depth, made
  today, present operations, mud weight, hours and, with Job costs, the
  day's cost and cost to date. Each line opens the day. "Add a day" as in
  stage 9.
- *Depth against days*: a line chart, depth downward, days from spud
  across, with the proposed depth as a dashed line.
- *Bits*: the bit record with cumulative hours, feet and feet per hour,
  and "Add a bit".
- *Costs*: stage 10's card, with the right-hand table switched between
  "By expense item" and "By class".

**A drilling day's page**, at
`/wells/{well}/events/{event}/days/{day}`. Report number and date,
Previous and Next, Print. Four cards: the day's figures (depth, TVD, made
today, present operations, summary, comments); the mud check; the time log
with its hours and total; and the bits that ran. With Job costs, a fifth
card lists the day's cost lines with the day's total and the cost to date,
and links to the job's Costs card for changes.

**Print.** The day page printed is the morning report: well, rig,
supervisor, report number and date at the top, then the same cards without
buttons.

**Wellbore.** Spud date, Reached TD on and Proposed depth appear on the
wellbore's card and in its dialog.

**Setup.** A Drilling operations page like the other lists, and a Drilling
class picker on expense items.

**Events tab.** A drilling job shows as any event does, with Drilling in
its Category column and nothing in the down-time columns.

## 10. The reports

A new group, Drilling:

- **Drilling days** (`drilling-days`): a line for each day of each
  drilling job in a date range: well, job, day number, date, days from
  spud, depth, TVD, made today, hours, mud weight, viscosity, present
  operations.
- **Drilling time by operation** (`drilling-time-by-operation`): for each
  job, a line an operation with hours and percent of the job's logged
  hours; totals by job. An option gives one line an operation across all
  jobs instead.
- **Bit record** (`bit-record`): a line a bit: well, job, number, size,
  make, type, serial number, depth in, depth out, feet, hours, feet per
  hour, average weight on bit and rotary speed over its runs.

Each respects access, takes the usual well filters, and prints and exports
as the others do.

## 11. Demo data

"Add a drilling job" on the Demo data page gives two demo wells a finished
drilling job each: nine to twelve days, a full twenty-four-hour time log a
day, a mud check, two or three bits with runs, spud and TD dates on the
wellbore, and, when the tenant has expense items, cost lines and an AFE.
Everything is generated. A second press is refused
(`WellStrap:DemoData:DrillingAlreadyLoaded`).

## 12. Upgrade

One migration adds the tables and columns. Existing tenants get the
drilling operations list from the data seeder on their next migration
run. Existing expense items have no drilling class until someone sets
one. Nothing existing changes value.

## 13. Tests that matter

- Time-log hours for a day starting at 06:00 that runs past midnight, and
  the refusals: past the day, same end time, a start-time change that
  strands a line.
- The day's Hours following the log.
- Made today across a missing depth and across a negative step.
- Bit sums and feet per hour with zero hours.
- A Drilling event refused a down time; an event with drilling records
  refused a category change.
- Allocation unchanged by a drilling job on a producing well.
- The day page and its data without Job costs: no amounts in the response.
- A limited user refused every drilling method on a well outside their
  access (the every-method guard).
- Removing a day, a job, a wellbore and a well leaves nothing behind.
- The three reports' figures agree with the pages.
- A workover's event page is unchanged.

## As built

Where this section and the ones above or below disagree, this section is
right.

- **One rule class.** `DrillingRules` holds every calculation: a clock
  time as minutes after the day's start, a line's hours, the day's hours,
  made today, days from spud, a bit's totals and feet per hour, and
  whether a change of start time fits. The pages and the reports call it.
- **Where records hang.** A `DrillingJob` sits beside the event and is
  saved, changed and removed with it by the event's own manager. Time-log
  lines and bit runs hang on the event's day, not on the day's figures,
  so a log can be keyed before any figure. The figures row is made with a
  6:00 start the first time it is needed.
- **The time log.** An end time must be on the quarter hour
  (`OffTheQuarterHour`). Two lines of a day cannot end together; that is
  refused by the manager and is not a database constraint. A change of
  start is refused (`PastTheDay`) when any line, kept at its clock time,
  would end before the new start or more than a day after it; otherwise
  every line keeps its clock time. Deleting the last line leaves the
  day's hours as they were.
- **Routes** under `/api/app/drilling`, each beginning with the event's
  id: `GET /{id}`, `GET` and `PUT /{id}/day/{dayId}`,
  `POST /{id}/line/{dayId}`, `PUT` and `DELETE /{id}/line/{lineId}`,
  `POST /{id}/bit`, `PUT` and `DELETE /{id}/bit/{bitId}`,
  `POST /{id}/run/{dayId}`, `PUT` and `DELETE /{id}/run/{runId}`. The
  operations list is at `/api/app/drilling-operations`.
- **Two more refusals** than section 7 lists: `UnknownBit` (a run naming
  a bit of another job) and `OffTheQuarterHour`.
- **Field entry.** Every field-entry change to a drilling job is refused,
  its comments included, and the page offers such a user no Edit button.
- **Deleting a wellbore** removes the drilling jobs of that wellbore:
  their events, days, logs, bits and costs.
- **Costs.** A holder of Job costs sees 0.00 for a day with no cost
  lines. Costs by class list the classes in their own order with "No
  class" last. The Costs card's By class switch is there only on a
  drilling job.
- **Operations** are offered to a tenant once, as expense items are; a
  tenant that deletes them is not given them again, except that the demo
  button puts back the ones its jobs name.
- **The wellbore's proposed depth** takes 0 to 60,000 ft like its other
  depths; the job's takes 0 to 40,000.
- **The screens.** The job's page shows chart and bits side by side only
  on a wide screen, and the day's page stacks Bits that ran and Costs
  today at full width. Print needed no style sheet of its own: the day
  page's buttons and action columns are left off the paper.
- **The reports.** Drilling days and Bit record are grouped by lease with
  the well's number. In Drilling time by operation the share is of the
  hours logged in the range, the column is "% of logged hours" and it has
  no total; "All jobs together" gives one line an operation. The existing
  Well events report now says Drilling for a drilling job.
- **Demo data.** The two wells are the first two, by lease and number,
  that have one wellbore and a total depth. Each job ends three weeks
  before its well's first status date. The expense items its costs name
  are added when missing and given a drilling class when they have none;
  a tenant with no expense items gets the jobs without costs. A full demo
  load includes the jobs.

## 14. Left to the builder

- Whether drilling days load with the event or by their own request.
- The chart component, following the Production tab's.
- How the time-log entry is laid out for quick keying.
- The exact default operations and their order.
- How the demo job's dates are placed relative to the well's first
  production.
