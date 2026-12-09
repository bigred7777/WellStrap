# WellStrap Stage 4: Production views and allocation

**Status:** Approved by the owner on 2026-12-09.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines its
stage 4 and builds on the stage 3A and 3B designs. Where they disagree, this
one wins.

## 1. Intent

A battery's tanks and meters say what a group of wells made together. After
stage 4 the product also says what each well made: every day's battery
production is shared among the wells flowing to it in proportion to their
latest tests. A production foreman sees the month by battery and can tell at a
glance which days could not be shared out and why. An engineer opening a well
sees what it has produced, by day and by month.

## 2. Goals, non-goals, anti-goals

**Goals**

- A stored allocation per completion and day: oil, water and gas, with the
  test it was based on.
- The allocation rule written down in one place in the domain layer, following
  the research data's rule case by case.
- Allocations are current as soon as an input is saved; nobody waits for a
  nightly job.
- A day that cannot be allocated says so, with the reason, instead of being
  blank.
- The wells' figures add up exactly to the battery's.
- Three screens: production by battery for a month, one battery's month, and a
  Production tab on a well.

**Non-goals**

- Partial-day downtime (hours down per well). A well is either producing on a
  day or it is not, by its status.
- Production targets and "net of target" figures.
- Regulatory or monthly reports, exports, and sales or revenue.
- Allocating injection, or allocating between zones by anything but tests.
- Limiting a user to some batteries (stage 5).

**Anti-goals**

- An allocation worked out by a rule that is not in this document.
- Wells that do not add up to their battery.
- A closed day's allocation changing because someone entered a late test.
- A stored allocation that differs from what a recalculation would give.

## 3. What the study of the research data showed

Rules only; no rows or names were copied.

- Allocation is one stored row per completion per day, rebuilt for a date
  range by a single procedure. A nightly job rebuilds the last 41 days, so
  figures can be a day stale.
- A completion takes part on a day when it has a battery, its status is one
  flagged "include in allocation", and its class is a producing one.
- Its basis is its latest test on or before the day that is marked for
  allocation. A 24-hour test dated that very day is used even when unmarked.
- Downtime is 100% when the day's status is not a producing one. Partial
  downtime from well-service records is in the rule but is present on almost
  no rows.
- Oil, water and gas are each shared on their own, by test less downtime over
  the battery's total of it, with special cases for one producing well, no
  producing well, missing tests and tests that are all zero (section 6).
- Monthly figures are sums of the daily ones, and blank when any day is blank.
- One report sets each battery's production beside the sum of its wells'
  tests.

## 4. Decisions

Agreed with the owner on 2026-12-09:

1. Allocations are stored, one row per completion and day.
2. They are recalculated in the save that changes an input, with a
   "Recalculate" action as a safety net.
3. A closed day's allocation is frozen. Someone with Close periods may
   recalculate closed days on purpose.
4. The rule follows the research rule as found.
5. Downtime is by status only.
6. Volumes are allocated to the hundredth and the remainder goes to one well,
   so wells add up to the battery.
7. A day that cannot be allocated is stored as such with its reason.
8. Three screens: Production, a battery's month, a well's Production tab.
9. Targets are left out.
10. One new permission, Production, to see the views.
11. Demo allocations are calculated from the demo gauging and tests, with an
    "Add demo allocations" button and named cases.

## 5. Approaches considered

- **Work allocations out when a screen asks.** Nothing to keep in step, but a
  month for a battery reads every test and assignment each time, and stage 5
  reports would repeat the work. Rejected.
- **Store them and rebuild nightly**, as the research data does. Simple, but
  figures are stale the day they are most looked at, and a job runner is one
  more moving part per tenant database. Rejected.
- **Store them and recalculate in the save that changes an input.** Chosen.
  It is how stage 3A keeps tank and battery volumes, so there is one habit to
  learn, and a rebuild-and-compare check can prove the stored rows right. The
  cost is that a backdated change does more work in its save.

## 6. The rule

For one battery and one day, for each of oil, water and gas separately.

**Who takes part.** Every completion whose assignment in force on the day
names this battery, has a status flagged *include in allocation*, and has a
producing class or none.

**Producing or not.** A participant is producing on the day when its status is
a producing one. This stage has no other downtime.

**Basis.** A participant's basis is its latest well test on or before the day
that is marked *use for allocation*; a test dated that day and run for exactly
24 hours counts even when unmarked. The basis rate is the test's stored daily
rate for the product. A producing participant's *effective rate* is its basis
rate; a participant that is not producing has an effective rate of zero,
except that a 24-hour test on the day itself is taken as it stands.

**Shut in today.** A participant *was just shut in* when it is not producing
on the day, its status changed that day, and it was producing the day before.

**Share.** Taking the cases in order:

1. The battery has no production figure for the day: not allocated, reason
   *not gauged*.
2. Exactly one participant is producing: it takes everything.
3. No participant is producing:
   a. the battery figure is zero: every participant gets zero;
   b. some were just shut in and each has a basis: they share by basis rate,
      or evenly when those are all zero;
   c. some were just shut in and one lacks a basis: not allocated, reason
      *no test*;
   d. otherwise: not allocated, reason *no producing well*.
4. A producing participant has no basis: not allocated, reason *no test*,
   naming how many wells lack one. (When the battery figure is zero every
   participant gets zero instead.)
5. Every producing participant's basis rate is zero: they share evenly.
6. Otherwise each participant's share is its effective rate over the sum of
   effective rates.

**Volumes.** Each participant's volume is the battery figure times its share,
rounded to the hundredth. Any difference between the sum and the battery
figure goes to the participant with the largest share (the first by well name
on a tie). A negative battery figure, which stage 3A allows on the day after a
haul was missed, is shared the same way.

**Products are independent.** Oil can be allocated on a day when gas is not.

## 7. Records

- **Well daily allocation**: completion, battery, date; for each product the
  allocated volume (empty when not allocated) and the share; the date of the
  test used and its three rates; whether the well was producing. One per
  completion and date.
- **Battery allocation day**: battery, date; for each product whether it was
  allocated or the reason it was not; the number of participants and of
  producing ones; the number lacking a test; the sum of effective rates per
  product (for the comparison with the battery figure). One per battery and
  date, for every day the battery has a production figure.

Both are rebuilt, never edited. Days exist only where the battery has a stored
production figure.

## 8. Keeping them current

The allocation calculator recalculates battery-days in the same save as:

- a battery's daily production changing (any gauging entry or recalculation
  of stage 3A): those days;
- a well test added, changed or removed: every day from the test's date up to
  the completion's next usable test, on the batteries it flowed to;
- a completion's assignment history changing (status, class or battery,
  including a correction or a deleted row): every day from the earliest date
  touched, on the old and the new battery;
- a status's or class's flags changing in Setup: every battery;
- a well, wellbore or completion being deleted: its batteries.

A day on or before the battery's closed-through date is skipped. The
**Recalculate** action on a battery's month redoes that month; it asks before
touching closed days and needs Close periods to do so.

A check, used by tests and available to support, rebuilds a battery's
allocations from scratch and compares them with what is stored.

## 9. Screens

Mockups are in `docs/mockups/stage-4/`.

- **Production** (new item in the main menu). A month, chosen with previous
  and next buttons, and a route filter. One row per battery: oil, water and
  gas for the month, days gauged, and a badge for days not fully allocated.
  A battery opens its month.
- **A battery's month.** Day by day: the battery's oil, water and gas, the sum
  of its wells' tests beside the oil figure with the difference, and whether
  the day was allocated or why not. A reason links to where it is fixed (the
  test sheet, the gauging sheet). Below, for one product at a time, a grid of
  days by wells with totals, and a list of the wells with the test each is
  running on and how old it is. **Recalculate** for those allowed.
- **A well's Production tab.** Allocated oil, water and gas by month, a month
  opened into its days with the battery and the test used, and a small chart
  of the last ninety days. For a well with more than one completion the
  completions are shown separately and summed.

A month or day that is not fully allocated never shows a total as though it
were complete: the total is marked partial.

## 10. Permissions

- **Production** (new): see the three screens. The administrator role gets it.
- Recalculating needs Production and Close periods.
- The well's Production tab also needs Wells.

## 11. Demo data

- Allocations are not planned: they are calculated from the demo gauging and
  tests when those are loaded, and by an **Add demo allocations** button for a
  tenant loaded before this stage.
- Named cases, placed in the last ninety days of the wells plan for new loads:
  a Mesa Verde Unit well that moves to another battery mid-month; one shut in
  for a week; one newly completed that waits some days for its first test, so
  its battery has days not allocated for *no test*; and a battery left with a
  single producing well.
- A tenant loaded earlier gets allocations from the history it has; the named
  cases appear only in a fresh load.

## 12. Testing

- The rule as plain arithmetic with hand-worked numbers, one test per case in
  section 6, including rounding and a negative day.
- Wells add up to the battery on every allocated day of the demo data.
- Each trigger in section 8 recalculates the right days and no closed day.
- Stored allocations match a rebuild after a run of mixed saves.
- Tenant isolation on both tiers.
- Screens: totals and partial marks, reasons and their links, the grid by
  product, the well tab by month and day, Recalculate with and without closed
  days.

## 13. Left to the builder

File layout, names of services and routes, the exact wording of reasons, the
chart's drawing, how many months the well tab offers, and which demo wells
carry the named cases.

## As built

Where this section and the ones above disagree, this section is right.

- A zero battery figure is shared as zero to every well before anything
  else is looked at, so a day nothing was made is allocated even when a
  well has no test.
- A battery with one producing well gives it everything, test or no test.
- Rows are stored for the wells on days that could not be allocated, with
  empty volumes, so the screens can show who was there and why.
- The battery's day stores the figures it was shared from. A closed day is
  redone by itself only when its stored figure no longer matches what
  gauging gives.
- A test saved for an earlier date redoes the days from that date up to the
  next usable test of the same completion, open days only.
- Recalculate needs the permission to close periods whether or not closed
  days are included.
- A well deleted after its days were closed stays on those days, named
  "(deleted well)", so the closed day still adds up.
- The well's Production tab covers thirty-six months and charts ninety
  days. Months open one at a time.
- Demo data: the three named cases are on existing Mesa Verde Unit wells
  (# 5 moves to Cottonwood North and back, # 7 is shut in for a week, the
  upper zone of # 1 is opened and waits ten days for its first test). The
  battery left with a single producing well was not built as a demo case;
  the rule is covered by tests.
- **Add demo allocations** works for any tenant that has gauged production
  and no allocations, demo or not, and includes closed days.
