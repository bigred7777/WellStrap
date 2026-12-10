# WellStrap Stage 8: Reports

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 8. Where they disagree, this document is right for stage 8. It builds
on stage 7 (`2026-12-09-wellstrap-stage-7-field-entry-design.md`), whose
starter roles gain the permission this stage adds.

Mockups: `docs/mockups/stage-8/`.

## 1. Intent

WellStrap holds wells, what is in them, what the batteries make and what
each well is credited with, and shows all of it on screens built for
entering and checking one well or one battery at a time. Nobody can yet ask
"every well's last test on the north routes" or "what did each battery make
last month" and take the answer to a meeting. After stage 8 there is a
Reports page with thirty reports over the data WellStrap already has, each
filtered the same few ways, readable on screen, printable, and downloadable
as an Excel workbook.

## 2. Goals, non-goals, anti-goals

**Goals**

- A Reports page listing the reports a user may run, in five groups.
- Thirty reports (section 6), every one over data that exists today.
- The same filters everywhere they apply: dates, operator, lease, battery,
  route, foreman, superintendent.
- Three outputs from one definition: the screen, a print layout, and an
  Excel workbook with typed cells.
- A limited user's reports cover only their access.
- Adding a report later is a small, self-contained piece of work.

**Non-goals**

- Net volumes, interests, production targets, the regulatory monthly
  report, well performance, run time, drilling, well servicing, pumping
  units: the data is not in WellStrap.
- Graphs beyond those the Production tab already draws.
- User-defined reports or saved filters.
- A production month other than the calendar month.
- PDF files made by the server. Print, and the browser's "save as PDF".
- Scheduling or e-mailing reports.

**Anti-goals**

- A report that shows a limited user a well or battery outside their
  access, a count that includes one, or a total that adds one in.
- A figure on a report that disagrees with the same figure on its screen.
  Reports read the stored volumes and allocations; they do not recalculate.
- A report that changes data.

## 3. What the study of the research data showed

It names 44 printable reports and feeds them from about 70 stored
procedures over 58 views. They fall into the five groups used here plus
drilling, well servicing, downtime, pumping units, interests and targets.
Nearly every report is cut the same ways: by company, superintendent,
foreman, pumper's route, battery or lease. Production reports come in gross
and net versions and with two sets of targets, and several come in a
"2nd through 1st" month as well as the calendar month. A separate table
holds user-defined exports to Excel. The printed layouts themselves could
not be seen, only the data behind them.

WellStrap takes the groups, the standard cuts and the report subjects, and
leaves the net, target and alternate-month variants until that data exists.

## 4. Decisions

1. Thirty reports, listed in section 6. (The first cut was described as 24;
   counted out, it is 30.)
2. A **Reports** item in the main navigation.
3. Standard filters, shown on a report only where they mean something.
4. On screen, **Print**, and **Download Excel** (a true .xlsx).
5. One new permission, **Reports**. A report also needs the permission for
   its data: Wells, Gauging or Production. The four starter roles get
   Reports; `admin` holds it as it holds everything.
6. Calendar months only.
7. No graphs.
8. No user-defined exports.
9. Each report is a definition run by one shared screen, one shared print
   layout and one shared Excel writer.

## 5. Approaches considered

- **Definitions on the server, one runner (chosen).** A report declares its
  group, title, permission, filters, columns and a query. One endpoint
  lists them, one runs them, one returns the workbook. The screen draws any
  report from what the server says about it. Thirty reports cost thirty
  queries and no new screens.
- **A page per report.** Each can look exactly as wanted, but thirty pages,
  thirty exports and thirty sets of tests, and the filters drift apart.
- **Export buttons on the existing screens.** Cheap, but the existing
  screens are per well or per battery; most reports cut across them.
- **A reporting tool beside the application** (SQL Server Reporting
  Services or similar). Powerful, but it reads the database directly and
  would have to re-implement tenancy and the access rules of stage 5.

## 6. The reports

Each row: what it lists, its filters beyond the standard ones, and the
permission its data needs.

**Wells** (Wells)

| Report | Lists | Dates |
|---|---|---|
| Well list | Wells with lease, operator, status, class, lift, API number, county and state, battery, route | None (as of today) |
| Well status history | Every history row of each completion, newest first within the well | None |
| Well status changes | Rows whose status differs from the row before, old beside new | Range |
| Active wells by month | Count of wells in an active status at each month end, and how many became active or inactive | Range of months |
| Assignment changes | Rows whose battery, route, foreman, superintendent or engineer differs from the row before | Range |
| Driving directions | Each wellbore's county, location, directions, latitude and longitude | None |

**Downhole** (Wells)

| Report | Lists | Dates |
|---|---|---|
| Wellbore and perforations | Each wellbore's depths and its perforations, open and closed | As of |
| Casing | Casing and liner strings in the hole with their components | As of |
| Rods and tubing | Tubing and rod strings in the hole with their components | As of, or run within a range |
| String tally | One chosen string's components in order with lengths, running total and depths | None (one string) |
| Cement | Cement jobs per wellbore with interval, volume and how the top was found | None |
| Pre-pull | For one well: depths, every string in the hole, open perforations, plugs and the last fluid level, on one page | As of (one well) |

**Well production** (Gauging for tests and fluid levels; Production for
allocations)

| Report | Lists | Dates |
|---|---|---|
| Well test detail | Tests in a range; or each well's most recent | Range |
| Last test of month | The test in use for allocation at each month end | Range of months |
| Daily well production | Allocated oil, water and gas per well per day, with subtotals by lease or battery | Range |
| Well allocations, daily | The same days with the test used, its age and the well's share | Range |
| Well allocations, monthly | One row per well per month: volumes and days allocated of days in the month | Range of months |
| Fluid levels | Fluid levels in a range, or each well's latest, with the well's last test beside it | Range |

**Battery production** (Gauging)

| Report | Lists | Dates |
|---|---|---|
| Daily production | Each battery's oil, water and gas per day, with comments and estimated days marked | Range |
| Production summary | One row per battery: total and daily average over the range, days gauged | Range |
| Production against average | Each battery's latest day beside its average over the days before, and the difference | A day and a number of days |
| Tank gauges | Gauges per tank per day with height, barrels and whether estimated | Range |
| Stock on hand | Barrels in each tank on a day, with battery totals | A day |
| Run tickets | Tickets with tank, disposition, purchaser, gross and net barrels, gravity and BS&W | Range |
| Meter volumes, daily | Readings and volumes per meter per day | Range |
| Meter volumes, monthly | First and last reading, total and daily average per meter per month | Range of months |
| Missing gauges | Batteries and tanks with no entry on days in the range that are not closed out as "no gauge" | Range |
| Battery setup | Each battery with its tanks, meters, closing date and the wells that flow to it | None |

**Injection** (Gauging)

| Report | Lists | Dates |
|---|---|---|
| Injection daily | Readings, adjustment, volume and pressures per well and product per day | Range |
| Injection monthly | Volume, days read and pressure range per well and product per month, with subtotals by lease or battery | Range of months |

## 7. How a report behaves

- **Opening.** A report opens with sensible dates (this month so far, or
  today) and no other filter, and runs when **Run** is chosen, not on every
  keystroke. Its filters and its last run are kept in the page address, so
  a report can be bookmarked or sent to a colleague, who sees it within
  their own access.
- **Columns** have a type: text, date, month, whole number, or a number
  with a fixed count of decimals. Numbers are right-aligned and formatted
  as they are on the screens they come from.
- **Grouping and totals.** A report may group its rows (by battery, lease
  or well) with a heading and a subtotal per group, and a grand total.
  Only columns that add up are totalled.
- **Size.** The screen shows up to 2,000 rows and says so when there are
  more, pointing at the download. The workbook holds up to 100,000 rows and
  says in its first rows when it was cut off.
- **Nothing found** is said plainly, with the filters that were used.
- **One-record reports** (String tally, Pre-pull) ask for the well, and the
  string where needed, instead of the standard filters.

## 8. Outputs

- **Screen.** Title, the filters as chosen, the time it was run, the table.
- **Print.** The same table without the site's menus and controls, with the
  tenant's name, the report's title, the filters in words, the date printed
  and page numbers where the browser gives them. Landscape for wide reports.
  Pre-pull prints as a one-page sheet laid out for the rig crew rather than
  as a table.
- **Excel.** One sheet. Title, filters and run time in the first rows; a
  frozen header row; dates as dates and numbers as numbers; group subtotals
  and the grand total as values. The file is named for the report and the
  dates, with only letters, digits, spaces, dots, dashes and underscores.

## 9. Access and permissions

- The Reports page lists only reports the user may run: Reports, plus the
  report's data permission.
- Every report's query starts from the user's visible wells or visible
  batteries (stage 5). A battery report for a limited user shows a visible
  battery whole, as the battery screens do.
- The filter choices offered (leases, batteries, routes and so on) are the
  ones the user can see.
- A test runs every registered report as a limited user with nothing
  assigned and requires no rows, and as a user limited to one route and
  requires every row to belong to it. A report cannot be registered without
  passing through it.

## 10. API

- List the reports the caller may run, with each one's group, title,
  description and filters.
- Run a report: its key and filter values in; columns, rows, group
  headings, totals, and whether it was cut off, out.
- Download a report: the same input; an .xlsx file out.
- Reading only. No report route changes anything.

## 11. Demo data and the guide

No new demo data: the demo tenant already has something for every report.
The guide gains a step that runs one report from each group, checks a total
against its screen, prints one and opens one workbook.

## 12. Testing

- Each report: a tenant seeded with a small known set, the report's rows
  and totals checked against values worked out by hand, on both tenant
  tiers for at least one report per group.
- Agreement: Daily production, Daily well production and Well allocations
  monthly equal the figures the Production and Gauging services return for
  the same days.
- Filters: each standard filter narrows the rows; a date range is
  inclusive at both ends; an end before the start is refused.
- Access: the two-sided test in section 9, over every report.
- Permissions: without Reports the list is empty and every run is refused;
  with Reports and without Gauging the gauging reports are absent and
  refused.
- Size: a report over the cap says it was cut off; the workbook holds more
  than the screen.
- Workbook: opens, has the header, typed cells and totals, and its name is
  clean.
- Screen: the list by group, a report with filters, run, grouping and
  totals, the empty answer, the cut-off note, the address keeping the
  filters, Print and Download.

## 13. Left to the builder

- The library that writes the workbook.
- How a report's query is written (LINQ over the repositories or a shaped
  read model), provided it goes through the access scope.
- Column order and wording within each report, guided by the screens the
  data already appears on.
- The order of building: the runner and one report per group first, then
  the rest group by group.

## As built

Where this section and the ones above disagree, this section is right.

- Thirty reports in five groups; a test holds the count and that every key
  is its own.
- The routes are `GET /api/app/reports`, `GET /api/app/reports/choices`,
  `POST /api/app/reports/run` and `POST /api/app/reports/download`.
- Every report is run by a guard test as an unlimited user, as a user
  limited to one route, and as a user assigned nothing. Each row names the
  well or battery it is about, and the guard fails for a row the user
  cannot see or a report it has no data to prove. The one report whose rows
  are counts (Active wells by month) has a test of its own, named in the
  guard.
- A day's row belongs where the well was on that day. A well that changed
  battery or route inside the range appears under each for its own days;
  "most recent" choices go by where the well is today.
- A battery matches the Route filter by its own route, and the Foreman and
  Superintendent filters when a well of theirs flows to it on the report's
  last day.
- An "active" well in Active wells by month is one in a status marked as
  producing. The month still running is counted as wells stand today.
- Assignment changes lists a change when the well was where the filters ask
  either before or after it.
- Last test of month takes only tests marked for allocation.
- Days allocated counts days on which something was credited to the well.
- Missing gauges chases a tank or meter from its first entry to the last
  day asked for, never past today; one never used is not chased.
- Stock on hand shows each active tank's latest known volume on or before
  the day, with the date it is known as of.
- Production against average averages over the days that have production
  in the window.
- Daily production's comments are the comments written on that day's
  entries.
- Injection, daily has a row per stored daily volume, estimated days
  included; Injection, monthly has separate barrels and MCF columns and, by
  battery, puts each day under the battery the well was on.
- Text in a workbook is always written as text, so a cell that starts with
  `=`, `+`, `-` or `@` is not a formula. Characters a workbook cannot hold
  are dropped, and text is cut at the cell limit.
- The time a report was run is the server's.
- Limits: 2,000 rows on screen, 100,000 in a workbook, 366 days, 60 months.
- The four starter roles hold Reports in new tenants. Existing roles are
  not changed.
- No new tables.
