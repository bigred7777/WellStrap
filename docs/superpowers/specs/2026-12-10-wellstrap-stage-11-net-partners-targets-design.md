# WellStrap Stage 11: Net production, partners and targets

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 11. Where they disagree, this document is right for stage 11.

Mockups: `docs/mockups/stage-11/`.

## 1. Intent

WellStrap says what each well made. It does not say how much of that is
the operator's, who else owns a share of the well, or what the well was
expected to make. A completion has carried a working interest and net
interests since stage 1B, and nothing has used them. After stage 11 every
well's production can be read gross or net, a well lists its partners, a
completion can carry a daily target, and six reports set production
against interests and targets. Stage 8 left these reports out because the
data behind them did not exist; this stage supplies it.

## 2. Goals, non-goals, anti-goals

**Goals**

- Net oil, gas and water for a well, worked out from its allocated volumes
  and the interests on its completion.
- A Gross and Net switch on the well's Production tab.
- A tenant list of partners, and on each well the partners in it, each with
  an optional working interest and a comment.
- A daily target of oil, water and gas for a completion, over a period.
- Production set against target, by month on the well and in a report.
- Six reports, making forty-one.

**Non-goals**

- Prices, revenue, taxes, royalty owners, division orders, payout and
  joint-interest billing.
- Interests that change with time: a completion has one set, and it is
  applied to every day.
- A second set of target figures, and targets for a battery or a lease.
- Net figures on the battery pages and on the reports that exist today.
- Partners' shares of a job's cost.
- A new permission.

**Anti-goals**

- A gross volume shown under a net heading, or a net figure made up for a
  well whose interest has not been entered.
- A net total that quietly leaves wells out: when wells are left out, the
  page or report says how many.
- A target compared with production over different days.
- A limited user seeing partners, targets or net volumes of a well outside
  their access.
- A net figure on one screen that disagrees with the same figure on
  another.

## 3. What the study of the research data showed

Interests sit on the completion as three fractions: working, net oil and
net gas. About a fifth of completions have them, the two net interests
nearly always agree, and they have changed over time on only a handful. A
few are plainly mistyped. Net volume is allocated oil times the net oil
interest, gas times the net gas interest, and water times the working
interest. Partners are a list of companies with contact details, linked to
wells, most wells having one and none more than four; the link has room for
a working interest that is almost never filled, and often a comment.
Targets are entered as a period, a start date and a number of days, with a
daily oil, water and gas figure, and are spread to one row a day. There
are two sets of figures. Few completions have targets, and within a month a
target is nearly always constant. A day with no target on a completion
that is not producing counts as zero. The reports list interests, list
targets, find gaps in targets, and set production against target, gross
and net.

## 4. Decisions

1. Net volumes, partners, targets and their reports in one stage.
2. A completion keeps one current set of interests, applied to every day.
3. Interests stay where they are: on the completion, entered as a fraction
   from 0 to 1 with Edit wells, shown as a percentage.
4. Net water is water times the working interest.
5. A missing interest gives a blank net figure, never zero and never gross.
6. Partners are a tenant list, and a well lists its partners with an
   optional working interest and a comment. More than 100% in total warns
   and still saves.
7. Everyone with Wells sees interests and partners.
8. A target is one set of daily figures for a completion from a start date
   to an optional end date. A new target ends the one before it.
9. A day with no target is zero when the completion is not producing that
   day, and blank otherwise. A day with a target keeps it whatever the
   status.
10. Six reports, making forty-one.
11. Gross and Net on the well's Production tab only.
12. The demo data gains partners and targets.

## 5. Approaches considered

For net volumes:

- **Worked out when asked for (chosen).** Net is the stored allocation
  times the completion's interest, computed in one place by every screen
  and report. Nothing new is stored, an interest correction shows at once,
  and no net figure can go stale. The cost is that past net figures move
  when an interest is changed, which follows from decision 2 and is said
  on the screen.
- **Stored beside each allocated volume.** Past figures stay as they were
  when the interest changes, which is what dated interests would give. But
  it needs every allocation redone to pick up a correction, and closed
  days are never redone, so a mistyped interest would be frozen into them.
- **Interests dated like the status and battery.** The faithful model.
  It means a fourth dated record on the completion, its own screen, and
  rules for what an entry in the past does to closed months, for something
  the study found changes on a handful of completions. Left for later.

For targets:

- **A period with a daily rate (chosen).** One row says "5.5 barrels a day
  from September until changed". It is how the figures are thought of and
  typed, and a month's target is the rate times the days.
- **One row per day.** What the research data ends up with after spreading
  the periods. Nothing is gained by storing it that way.
- **A monthly total.** Common in budgets, but it has to be split back into
  days to compare with part of a month or a range that crosses months.

## 6. The records

**On the completion** (there since stage 1B, unchanged)

| Field | Notes |
|---|---|
| Working interest | A fraction from 0 to 1. Optional. |
| Net oil interest | A fraction from 0 to 1. Optional. |
| Net gas interest | A fraction from 0 to 1. Optional. |

**Partner** (a tenant list)

| Field | Notes |
|---|---|
| Name | Required, unique in the tenant without regard to case. |
| Contact | The person to ask for. Optional. |
| Phone, email | Optional. Email is not checked beyond its length. |
| Address | Free text, several lines. Optional. |
| Notes | Free text. Optional. |
| Active | An inactive partner stays where it is and is not offered. |

**Partner in a well**

| Field | Notes |
|---|---|
| Partner | From the list. A partner is in a well once. |
| Working interest | A fraction from 0 to 1. Optional. |
| Comment | Free text. Optional. |

**Target** (on one completion)

| Field | Notes |
|---|---|
| From | The first day it applies. Required. |
| To | The last day it applies. Optional: empty means until changed. Not before From. |
| Oil, water, gas | Per day, gross: barrels, barrels, MCF. Each optional and not negative; at least one is given. At most 999,999.99. |
| Comment | Free text. Optional. |

A completion's targets never overlap. Saving a target cuts short an
earlier one that runs into it, to the day before the new one starts, and
the dialog says so before saving. A target that would overlap one starting
on or after its own start is refused, in words. Two targets of a
completion cannot start on the same day.

## 7. The arithmetic

- **Net oil** = oil × net oil interest. **Net gas** = gas × net gas
  interest. **Net water** = water × working interest. Each is blank when
  its interest is not entered.
- Net is worked out from the stored daily volume and summed, then shown to
  the same decimals as the gross figure. A month's net is the sum of its
  days' net, not the month's rounded gross times the interest; with one
  interest for every day the two agree to within rounding of the display.
- **A day's target** for a completion is the figures of the target that
  covers the day. With none, it is zero when the completion's status that
  day is not producing, and blank otherwise.
- **Target over a range** is the sum of the day's targets over the days in
  the range on which the completion has an allocation, the same days its
  production covers. A day with no allocation, because the battery was not
  gauged or the completion was on no battery, counts on neither side. A
  day on which the well was down or shut in has an allocation of nothing
  and counts on both.
- A range with a blank target on any counted day and a figure on others
  totals the figures it has; the count of days with no target is shown
  beside it in the report.
- **Difference** = production less target. **Percent** = production over
  target, to one decimal, blank when the target is zero or blank.
- **Net target** = target × the same interest as the volume it is set
  against.
- Partners' working interests on a well are added up for show. They are
  not used in any volume.

All of it is in one domain class that the screens and the reports call.

## 8. Who may do what

| | Needs |
|---|---|
| See a completion's interests and a well's partners | Wells |
| Add, change or remove a partner in a well | Edit wells |
| Keep the partner list | Setup |
| See net volumes and targets on the Production tab | Wells and Production |
| Add, change or delete a target | Edit wells (and Production, to reach the tab) |
| Run the four production reports | Reports and Production |
| Run Interests and Partners by well | Reports and Wells |

No new permission and no change to the starter roles. Everything is inside
the user's access: a well outside it has no partners, targets or net
volumes to them, and a report counts only wells they may see. A partner
that is in a well cannot be deleted; it can be made inactive. The number
of wells a partner is in, on the Setup page, counts only wells the user may
see. Deleting a well removes its partners and its targets; deleting a
completion removes its targets.

## 9. The screens

**The well's Production tab** gains a Gross and Net switch. In Net every
volume on the tab is net, the chart and the days included, the headings
say Net, and a line gives the interests used. A completion with an
interest missing shows that volume blank in Net, with a line saying which
interest is missing. The choice is kept in the address, so a link opens
the same view. The By month table gains two columns when the completion
has a target on any day shown: the oil target and production against it,
both following the switch. Below it a **Targets** card lists the
completion's targets, newest first, with Add and Edit for someone with
Edit wells; Edit holds Delete. On a well with several completions the
card follows the completion chosen above it.

**The well's Overview** gains a **Partners** card under the completions:
partner, working interest as a percentage, comment and a total. Add and
Edit for someone with Edit wells; Edit holds Remove. A total above 100%
shows a warning on the card.

**Setup** gains a **Partners** page beside Expense items: name, contact,
phone, email, the number of wells, state, with New, Edit and Delete as on
the other Setup pages. Address and notes are in the dialog.

**The completion dialog** is unchanged.

## 10. The reports

In the Well production group, needing Production:

| Report | Rows | Notes |
|---|---|---|
| Net production monthly | A completion and a month | Gross and net oil, gas and water, and the three interests. By month over a range of months. Subtotals by lease. A line says how many completions had an interest missing. |
| Production against target | A completion | Over a range of days: days allocated, then oil, gas and water each with target, difference and percent (water without the difference). An option chooses Gross or Net. Lists only completions with a target on some counted day. Subtotals by lease. |
| Targets | A target | Every target in force on some day of the range: well, from, to, oil, water, gas, comment. |
| Missing targets | A run of days | Runs of days in the range on which a completion was producing and had no target: from, to, days. An option chooses between completions that have ever had a target (the default) and every producing completion. |

In the Wells group, needing Wells:

| Report | Rows | Notes |
|---|---|---|
| Interests | A completion | Working, net oil and net gas interest as percentages, status, and the number of partners in the well. As of today. |
| Partners by well | A partner in a well | Partner, working interest, comment, with the well's total. A filter on partner. |

Percent columns in subtotals and totals are worked out from the summed
production and target, not averaged. Net totals leave out a completion
whose interest is missing and the report says how many.

## 11. Demo data

A dozen partners with made-up names, contacts and `.example` addresses,
one of them the operator. Every demo well gets one to three, most with
working interests that add to 100%, a few with none entered, and two wells
that add to more than 100% so the warning can be seen. About a fifth of
producing demo completions get targets: calendar-quarter periods over the
last year near what the well has been making, with a gap of a month or two
on a few, and one open-ended. An "Add demo partners and targets" button
completes a tenant loaded before this stage, once. Demo completions
already have interests.

## 12. Upgrade

Three tables: partners, partners in wells, and targets. No column is
added and no existing row is changed. No permission is added and no role
changes. Net figures appear at once for every completion that already has
interests.

## 13. Tests that matter

- The mockup's figures: Mesa Verde Unit # 5 at 82.5% net in November, and
  the same numbers from the tab's service and from each report.
- A missing interest: blank, never zero, never gross, and counted in the
  "left out" line.
- A target cut short by a later one; the refused overlaps; two on one day.
- Target and production over the same days: an unallocated day counted on
  neither side, a shut-in day on both, a month in progress.
- A day with no target, producing and not producing.
- Percent in totals from sums; a zero target.
- Partners adding to more than 100%; a partner in a well twice refused; a
  partner in use not deleted.
- A limited user: each service method and each report, on a well outside
  their access; the count of wells on the Setup page.
- Deleting a well or a completion with partners and targets.

## As built

Where this section and the ones above or below disagree, this section is
right.

- **One rule class.** `NetRules` holds the arithmetic: a day's net, a
  day's target, a period's sums, difference and percent, and rounding for
  show (two decimals, halves away from zero). The Production tab's service
  and all four production reports call it.
- **Against target, exactly.** For each product, the target is summed over
  the days that product was allocated to the completion, and production is
  set against it over the days that also had a target. Section 7 summed
  "the figures it has" against the whole range's production; that would
  compare different days. The month and the report still show how many
  days had production and how many of those had no target.
- **A day with no target** on a completion that is not producing has a
  target of nothing. A month of only such days shows a target of 0.00 and
  no percent.
- **Net sent, not switched.** The well's production answer carries net
  beside gross for every month and day, with the completion's interests,
  which of them are missing, and for each month the oil target, difference
  and percent, gross and net. The Gross and Net switch chooses which to
  show and is kept in the address as `?view=net`.
- **Targets.** Routes under `/api/app/targets`: `GET /{wellId}/for-well`,
  `POST /{completionId}/to-completion`, `PUT` and `DELETE /{targetId}`.
  A new target cuts short an earlier one that runs into it, even when the
  new one ends before the earlier one would have; the rest of the earlier
  one is not kept. An edit never cuts a neighbour: it is refused. One
  target per completion per start day is also held by the database.
- **Partners.** Routes under `/api/app/partners`: the list at the root and
  `/{id}`; a well's partners at `/{wellId}/for-well`, `/to-well`,
  `/in-well/{wellPartnerId}` and `/from-well/{wellPartnerId}`. A line in a
  well cannot be pointed at another partner. Everyone with Wells can read
  the list of names; the count of wells beside each counts only wells the
  reader may see.
- **Reports.** A column can be a percentage of two others, and its
  subtotal and total then come from their sums. A report can add notes,
  shown under the table, printed, and written under the totals in the
  workbook. Missing targets goes by each completion's status day by day up
  to today, whether or not the battery was gauged, so it is wider than the
  tab's "days had no target". Partners by well has no per-well total and
  no partner filter.
- **Demo data.** Every demo well has the operator as a partner and up to
  two others; every tenth has no interests entered; two add up to 104%.
  Every fifth producing completion with a test gets four quarterly targets
  at 110%, 105%, 100% and 97% of its latest test, the current quarter
  until changed; one in four has two months without a target. A tenant
  with no well tests gets partners and no targets.
- **Not built:** interests that change with time, a second set of targets,
  targets for a battery or lease, net figures on the battery pages and the
  older reports, prices and revenue, and partners' shares of costs.

## 14. Left to the builder

- Names of routes, classes and columns.
- The layout of the Targets and Partners cards beyond what the mockups
  show.
- Exact wording of refusals and notes.
- How many decimals a target shows beyond two.
