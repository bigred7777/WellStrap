# WellStrap Stage 9: Well events and downtime

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 9. Where they disagree, this document is right for stage 9.

Mockups: `docs/mockups/stage-9/`.

## 1. Intent

Today WellStrap knows that a well exists, what is in it, and what it made.
It does not know what happened to it: that it went down on Tuesday afternoon
with a parted rod, that a rig was on it Thursday and Friday, that it came
back on Saturday morning. So nobody can see which wells are down right now,
and a well that was down for most of a day is still given a full day's share
of its battery's production. After stage 9 a well has a history of events,
a pumper can mark a well down and back on from the field, and allocation
gives a well that was down for part of a day a smaller share for that day.

## 2. Goals, non-goals, anti-goals

**Goals**

- A well event: what happened, when the well went down and came back on,
  why, what failed, and a day-by-day log of the work.
- A pumper marks a well down and back on in two taps, without being able to
  change anything else about the well.
- A page that lists the wells that are down now, and for how long.
- Allocation reduces a well's share of a day by the part of that day it was
  down, by a rule written in section 7.
- Two reports: downtime per well over a range, and the events themselves.

**Non-goals**

- Costs, expense items, service companies as a list, and AFEs. They are
  stage 10, built on the daily log this stage adds.
- Run time (cycle timers) and pumping unit inspections.
- A lease's "maximum days down" limit and any alert built on it.
- Downtime for batteries, compressors or surface pumps.
- Changing a well's status from an event. Status changes stay as they are,
  and stay the way to take a well out of production for the long term.

**Anti-goals**

- A well's share of a day changing by a rule that is not written down here.
- A change to downtime silently altering a closed day's allocation.
- The wells' volumes for a battery and day no longer adding up to the
  battery's figure.
- A holder of field entry changing an event's work log or failure record,
  or anything else on the well, through the screens or the API.
- A limited user seeing or changing an event on a well outside their access.

## 3. What the study of the research data showed

One record there does two jobs. Most are light marks that a well stopped
producing and when it was restored; about a quarter of those were never
closed. A minority are real jobs with a day-by-day operations log, and a
smaller group carry failure analysis: what failed, why, and how deep. Costs
hang off the days of the log. The record belongs to the well, not to one of
its completions.

Downtime is worked out per well from the stopped and restored times of its
events. Overlapping intervals are merged, and one that was never closed
runs on. Allocation takes the share of the day covered and multiplies the
well's test rate by what is left. When that leaves no well with a rate to
share by, the day is shared by the plain tests instead.

Run time is entered but nothing reads it. Pumping unit inspections are rare.

## 4. Decisions

1. This stage: the event, its down and back-on times, reason, category,
   status, failure fields and daily log. Costs and AFE wait for stage 10.
2. One record, the well event, serves both the quick mark and the full job.
3. An event belongs to a well. Its downtime applies to every completion of
   the well.
4. Down and back on are a date and a time. Allocation uses the share of
   each day covered.
5. A well marked down with no back-on time is down until someone marks it
   back on.
6. A downtime change redoes open days at once. Closed days keep what they
   had until someone who may close periods redoes them (the stage 4 rule).
7. Marking down and back on needs field entry or Edit wells. The rest of an
   event needs Edit wells. Seeing events needs Wells.
8. Category is fixed: subsurface, surface, other. Reasons and event statuses
   are tenant lists with starter values.
9. An Events tab on the well and an Events page for the tenant.
10. Two new reports, Downtime and Well events, making thirty-two.
11. The demo data gains events.
12. Run time and pumping unit inspections are left out.

## 5. Approaches considered

- **One event record with optional downtime (chosen).** A quick mark is an
  event with only a down time and a reason; a job is the same record with
  more filled in. A mark can grow into a job when the rig arrives, with no
  copying. It matches how the research data is used.
- **Downtime as its own record, linked to an optional job.** Cleaner in
  theory, but the pumper's mark and the engineer's job are about the same
  occurrence, and two records invite one being closed and the other not.
- **Downtime as hours on the daily entry sheet.** Simple to allocate from,
  but it cannot say a well is down now, loses the reason and the work, and
  has to be typed again every day a well stays down.

## 6. The well event

| Field | Notes |
|---|---|
| Well | Required. Never changes. |
| Category | Subsurface, surface or other. Required. |
| Reason | From the tenant's list. Optional. |
| Status | From the tenant's list (waiting on rig, in progress, complete, …). Optional. |
| Summary | One line. Required. A quick mark fills it from the reason. |
| Down from | Date and time production stopped. Optional: not every event stops the well. |
| Back on | Date and time production was restored. Needs a down time, and must be after it. |
| Work started, work ended | Dates. Optional. Ended is not before started. |
| Rig or contractor | Free text. |
| What failed, cause, depth | Free text, free text, feet. Optional. Depth is not below the deepest wellbore's total depth when that is known. |
| Comments | Free text. |

Its **daily log** has one line per work date: the date, hours, and what was
done. Two lines may not share a date.

Rules:

- Times are the wall-clock time where the well is, as typed, with no time
  zone, like every date in WellStrap.
- A down time may not be later than now, nor a back-on time.
- A well has at most one event that is down with no back-on time. Marking a
  well down while it is already down is refused, naming the open event.
- Events with both times may overlap; their downtime is merged, never
  counted twice.
- An event's date, for lists and reports, is its down time, else the day
  work started, else the day it was created.
- Deleting an event removes its log and its downtime.

## 7. Downtime and allocation

For a well and a day, **hours down** is the length of the day covered by
the well's down-to-back-on intervals, overlaps merged, an open interval
running to the end of the day. It is between 0 and 24.

Stage 4's rule shares a battery's figure among its wells by each well's
test rate. Stage 9 changes one thing: a producing well's rate for the day
is its test rate multiplied by the share of the day it was up.

    rate for the day = test rate × (24 − hours down) ÷ 24

Then:

- A well down for the whole day has a rate of zero and takes no share.
- A well tested for a full 24 hours on the day itself is taken as up all
  day, whatever its events say. The test is the better evidence.
- If downtime leaves no well on the battery with a rate above zero, but
  without downtime there would have been, the day is shared as if there had
  been no downtime, and each well's row still shows its hours down. A
  battery that made oil had a well making it.
- A battery with one producing well still gives that well everything.
- A well whose status is not a producing one is treated exactly as in
  stage 4. Its events change nothing.
- Rounding and the leftover hundredth go as in stage 4, so the wells still
  add up to the battery.

Each stored well-day gains **hours down**, shown wherever the day is shown.

When an event's down or back-on time is added, changed or removed, every
open day from the earliest day touched to the latest is redone for each
battery the well's completions flowed to on those days. Closed days are
left as they were; the Production page's existing action redoes them for
someone who may close periods, and the event's screen says when closed days
were left alone. A well left down keeps getting no share on each new day as
it is gauged.

Nothing changes for a tenant with no events: the upgrade alters no stored
allocation.

## 8. Permissions and access

| Action | Allowed with |
|---|---|
| See events and the Events page | Wells |
| Mark a well down; mark it back on | Field entry, or Edit wells |
| Change an event's down time, back-on time, reason and comments | Field entry, or Edit wells |
| Change anything else on an event, and its daily log | Edit wells |
| Delete an event that has only what field entry can set | Field entry, or Delete wells |
| Delete any other event | Delete wells |

No new permission. The Pumper starter role already holds field entry, so
pumpers can mark wells down and on after the upgrade with no change to any
role. This closes the open item about pumpers marking wells down.

Everything is inside the user's access (stage 5): events are seen and
changed only on wells the user can see, and the Events page and both
reports list only those.

## 9. Lists

Two new tenant lists in Setup, with starter values for new tenants and,
once, for existing ones:

- **Event reasons:** rod part, tubing leak, pump change, stuck pump, hole in
  casing, polished rod or stuffing box, pumping unit repair, electrical,
  flowline leak, weather, waiting on rig, other.
- **Event statuses:** waiting on orders, waiting on rig, in progress,
  complete.

Like other lists, entries can be added, renamed and made inactive.

## 10. Screens

- **Well page, Events tab.** The well's events, newest first: date, summary,
  category, reason, status, down from, back on, hours down. Above the list,
  **Mark down**, or **Back on** when the well is down. Edit wells adds **Add
  an event**.
- **Well page, header.** A well that is down shows "Down since" with the
  time, on every tab.
- **Mark down dialog.** Down from (now, by default), reason, comments.
  **Back on dialog.** Back on (now, by default), comments.
- **Event page.** Everything about one event, and its daily log with Add,
  Edit and Delete per line. Someone with field entry only sees the whole
  event and can change the four things in section 8.
- **Events page**, in the navigation after Production. Every event the user
  can see, with filters for down now, category, reason, lease, route and
  dates. It opens on **Down now**, longest down first.
- **Production pages.** A well's day shows its hours down beside its share.
- **Setup.** The two new lists.

## 11. Reports

Both under Wells on the Reports page, both needing Wells.

| Report | Shows | Dates |
|---|---|---|
| Downtime | Per well: events, hours down and percent of the range down, with subtotals by lease | Range |
| Well events | Each event: date, well, summary, category, reason, status, down from, back on, hours down, what failed | Range |

Downtime counts only the hours inside the range, and a well still down is
counted to the end of the range or now, whichever is earlier. Well
allocations, daily gains an hours-down column.

## 12. API

- Events: list (with the Events page's filters), one event with its log,
  the events of one well, create, update, delete.
- Mark down (a well) and mark back on (an event), each a small action of
  its own, as the location change was in stage 7.
- Daily log: add, update, delete a line.
- All go through the access scope and the guard test that every service
  method must be decided as scoped or open.

## 13. Demo data

The demo tenant gains a few hundred events over the last two years: mostly
short marks with both times, some jobs with a three-to-five-line log and a
failure record, a handful of part-day downtimes in the last month so that
allocation visibly changes, and six wells down now. Mesa Verde Unit # 5
gets a rod part with a rig job. As in earlier stages, a tenant loaded before
this stage gets them from an **Add events** button, and its open days are
then redone.

## 14. Testing

- The rule in section 7, free of storage: part-day, whole-day, overlapping
  events merged, an open event, a full-day test overriding downtime,
  everyone down, one well alone, and the wells adding up to the battery.
- Saving, changing and deleting a down or back-on time redoes exactly the
  open days it touches, on each battery the well flowed to, and leaves
  closed days alone; the redo action then brings them in line.
- A well that moved battery while down is reduced on each battery for its
  own days.
- The event's rules: back on after down, no future times, one open downtime
  per well, one log line per date.
- Permissions as in section 8, each row both ways, through the service.
- A limited user sees and changes events only on their wells; the Events
  page and both reports list only those.
- An upgrade changes no stored allocation and adds the two lists once.
- Screens: Mark down and Back on appear for the right holders and send only
  their fields; the header shows a down well; the Events page opens on Down
  now.
- Both reports pass the every-report guard; Downtime agrees with the stored
  hours down.

## 15. Left to the builder

- How date-and-time is stored and typed, provided it is wall-clock time
  with no zone.
- Whether the event page is a page or a wide dialog.
- The exact starter list entries.
- How "hours down" is rounded for display, provided allocation uses the
  exact share.
- How the redo after a downtime change is bounded for a well left down for
  a long time.

## As built

Where this section and the ones above disagree, this section is right.

- **The rule.** A producing well down for the whole day does not count as
  producing that day: it needs no test, and a single well that was up takes
  everything. The day is shared as if nobody had been down only when no
  producing well was up at all. Wells that were up but all test zero still
  share evenly, as in stage 4.
- **Hours down** are stored on every well-day in the allocation, to the
  hundredth of an hour, as the events say, even where a full-day test or a
  non-producing status means the share was not reduced.
- **What is redone.** When a down or back-on time is added, changed or
  removed, the open days either the old or the new interval covers are
  allocated again on every battery a completion of the well has flowed to.
  A well left down reaches every later day; the calculator only works on
  days that have a production figure, which bounds it.
- **Times** are kept to the minute. A time more than five minutes ahead of
  the server's clock is refused. Times have no zone.
- **Checked before changed.** An event is checked in full before anything
  on it is set, so a refused change leaves it as it was.
- **An event's date** is stored: the day it went down, else the day work
  started, else the day it was recorded.
- **Open** means down, or work started and not ended.
- **Routes** are under `/api/app/well-events`. Methods that start an event
  take the well's id (`GET /{id}/for-well`, `POST /{id}`,
  `POST /{id}/mark-down`); the rest take the event's (`GET`, `PUT`,
  `DELETE /{id}`, `PUT /{id}/field`, `POST /{id}/mark-back-on`,
  `POST /{id}/day`, `PUT` and `DELETE /{id}/day/{dayId}`). There is no
  choices method: reasons and statuses come from the lists service.
- **The Route filter** on the Events page means wells on the route today.
- **Closed days left** are the closed days an event covers whose stored
  hours down differ from what the well's events now say.
- **The lists** are offered once per tenant, recorded in the setting
  `WellStrap.EventListsOffered`. An entry a tenant deletes is not put back.
- **Deleting a line of the log** needs Edit wells on the server; the screen
  shows the button only to someone who also holds Delete wells.
- **Reports.** Downtime's percent is over the days in the range the well
  was where the filters ask, and a well still down is counted to now. Its
  event count is of events filed in the range, so a well that went down
  before the range can show hours with no events. Well events shows times
  as text, and "Still down" with no hours for an open event.
- **Demo data.** About 260 past events however many wells there are, eight
  part-day outages in the last month at most, six wells down now. The
  first lease has nothing in the last hundred days, so its allocation
  cases read as before; its well 5 has a rod job 150 days back.
- **Upgrade.** Two tables, one column, two lists. No stored allocation
  changes, and no role changes.
