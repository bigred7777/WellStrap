# WellStrap Stage 17: Time zones

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 17. Where they disagree, this document is right for stage 17.

Mockups: `docs/mockups/stage-17/`.

## 1. Intent

WellStrap decides "today" and "now" from two clocks: the server's, in
twenty-six places, and the browser's, in about twenty. While the server and
the people share a zone nobody notices. On a hosted server set to UTC, an
operator in Central time gets tomorrow's date accepted after 6 PM, a well
that is still down shows six hours too many, and a time typed for "now" can
be refused as in the future.

After stage 17 each tenant has one time zone, and that zone's clock decides
"today" and "now" for everyone in the tenant, on the server and in the
browser.

The research data holds nothing about time zones. The old system ran on one
office's clock.

## 2. Goals, non-goals, anti-goals

**Goals**

- One time zone for each tenant, chosen when the tenant is created and
  changeable in Setup.
- Every rule that asks "is this after today?" or "is this in the future?"
  asks the tenant's clock.
- Every page that offers "today" offers the tenant's today, whatever the
  device's clock says.
- Hours down are counted through the zone's rules, so a day on which the
  clocks change has 23 or 25 hours.
- A stamp the system writes is stored in UTC and shown in the tenant's zone
  with the zone's short name.
- Where a time is typed, the page says which zone it is in.

**Non-goals**

- A zone for each user, battery or lease.
- Converting stamps already stored on a development database.
- The host side. It has no field day and stays on the server's clock.
- Showing one tenant's records in another zone.

**Anti-goals**

- Changing a stored date or time because the zone changed. A gauge taken on
  the 4th stays on the 4th.
- Two people in one tenant disagreeing about which day a sheet belongs to.
- A time that reads differently in the browser than it was typed.

## 3. Constraints

- Dates stay dates and event times stay wall-clock times with no zone, read
  as the tenant's local time. No migration of data.
- Zones are named by their IANA names (`America/Chicago`), which work on a
  Linux or a Windows server.
- No new permission. Setup's permission covers the Setup page; creating a
  tenant is the host's.

## 4. Approaches

**Whose clock**

1. *One zone for each tenant* (picked). The field day is the same day for
   the pumper, the foreman and the engineer.
2. *Each user's zone.* Two people would disagree about which day a sheet
   belongs to.
3. *A zone for each battery or lease.* Right for an operator spread across
   zones, and it touches every rule that compares two dates. Left until
   someone needs it.

**What is stored**

1. *Wall-clock values, as now* (picked). Nothing stored changes; only the
   clock that "today" and "now" are read from.
2. *Instants in UTC for event times.* Durations become simple, but every
   stored time would be converted, every screen would convert back, and a
   change of zone would move times a person typed.

**Where the zone is kept**

1. *ABP's own time zone setting, held for the tenant* (picked). It is
   cached, it already reaches the browser with the rest of the application
   configuration, and it needs no new table.
2. *A column on the tenant's profile.* One more thing to read on every
   request and to send to the browser by hand.

## 5. The tenant's clock

One domain service, `TenantClock`, is the only place the product asks the
time.

- `Now`: the wall-clock time in the tenant's zone.
- `Today`: its date.
- `Zone`: the zone's IANA name, and `ShortName(at)`: "CST" or "CDT" for a
  given wall-clock time.
- `Hours(from, to)`: the real hours between two wall-clock times in the
  zone.
- `HoursIn(day)`: 24, or 23 or 25 on a day the clocks change.

The zone is the tenant's value of ABP's time zone setting. A tenant with no
value, which is every tenant that exists today, uses the server's zone, so
nothing changes for it until someone sets one. On the host side there is no
tenant and the server's zone is used.

Every use of the server's clock for "today" or "now" in the product moves to
`TenantClock`. A test fails if product code outside `TenantClock` reads the
clock directly.

**Times that do not exist, and times that happen twice.** In spring an hour
is skipped: a time typed inside it is read as the same minutes past the
next hour. In autumn an hour happens twice: a time typed inside it is read
as the first of the two.

## 6. Hours down

- A well still down is counted to the tenant's now.
- The hours between a down time and a back-on time are the real hours in
  the zone. Down at 11 PM and back on at 4 AM across the spring change is
  4 hours, not 5.
- A day's hours down are out of that day's real length. The share of a day
  a well was up, which the allocation uses, is its hours up over 23, 24 or
  25.
- "In the future" for a typed time is later than the tenant's now plus the
  grace the rule already allows.

## 7. The browser

The tenant's zone reaches the app with the application configuration it
already loads at sign-in.

- `todayIso()` and the current month are worked out in the tenant's zone.
  This also mends the current-month fault, which used the UTC month.
- The latest date a date box allows is the tenant's today.
- A dialog where a time is typed (a well going down or coming back on, a
  drilling day) says under the field which zone it is in: "Central time
  (Chicago)".
- On the host side, and before the configuration has loaded, the device's
  clock is used as now.

## 8. Stamps

A stamp is a time the system writes, not a person: when a report ran, when a
record was created or changed.

- The server's clock is set to UTC for stamps, so what is stored is UTC.
- Event times are marked so that this never touches them: they are stored
  and sent exactly as typed, with no zone and no "Z".
- The only stamp the product shows today is a report's "ran" time. It is
  shown in the tenant's zone with the short name: "Ran Dec 9, 2026 5:44 PM
  CST". The printed report and the Excel file say the same.
- Stamps already in a development database were written in the server's
  local time and will read a few hours off. They are not converted. No
  production data exists.

## 9. Setting the zone

**Creating a tenant.** The dialog has a required **Time zone** choice. It
starts on the server's zone. The choice lists the usual zones by name, with
"Other…" opening every zone:

| Shown as | Zone |
|---|---|
| Eastern (New York) | `America/New_York` |
| Central (Chicago) | `America/Chicago` |
| Mountain (Denver) | `America/Denver` |
| Mountain, no daylight saving (Phoenix) | `America/Phoenix` |
| Pacific (Los Angeles) | `America/Los_Angeles` |
| Alaska (Anchorage) | `America/Anchorage` |
| Hawaii (Honolulu) | `Pacific/Honolulu` |

**Setup, Time zone.** A page in Setup for whoever has the Setup permission:
the zone, the time there now, and Change. Before saving a change the page
says what it does and does not do:

> Dates and times already entered keep their values. A well marked down at
> 6:30 AM stays at 6:30 AM. What changes is which moment counts as "now"
> and which day counts as "today".

A change is refused when the name is not a zone the server knows.

**Existing tenants** are given no value and so keep the server's zone. The
Setup page shows them the server's zone with the words "not set: using the
server's".

**The tenant list** on the host side shows each tenant's zone.

## 10. Who sees what

| Thing | Needs |
|---|---|
| The zone's name on a time field, and stamps in the zone | Anyone signed in to the tenant |
| Setup, Time zone | Setup |
| A tenant's zone when creating it, and in the tenant list | The host's tenant permission |

## 11. Demo data

The demo load dates everything from the tenant's today. A demo tenant gets
the zone chosen for it like any other.

## 12. Testing

- `TenantClock` against a fixed instant: now and today in a zone west and a
  zone east of UTC; the fallback to the server's zone; the host side.
- The spring and autumn changes: a skipped time, a repeated time, hours
  across each, and a day's length of 23, 24 and 25.
- A rule that says "not after today" accepts the tenant's today and refuses
  its tomorrow when the server's date differs, in both directions.
- A well still down: its hours are counted to the tenant's now.
- The allocation's share of a day up on a 23-hour and a 25-hour day.
- An event's times come back from the API exactly as sent, with no "Z".
- A report's ran time is UTC in the API and is shown in the tenant's zone.
- Creating a tenant with a zone; with none; with a name that is not a zone.
- Setup's page: shows, changes, refuses a bad name, needs Setup.
- The browser: today and the month in a zone on either side of midnight
  from the device; the zone's name under each time field.
- No product code outside `TenantClock` reads the clock.

## 13. Left to the builder

- How `TenantClock` reaches the places that need it.
- The wording of the zone's name under a field for a zone that is not in
  the short list.
- Whether the full list of zones is sent with the page or asked for.

## 14. Guide

A step in `docs/operations/first-run.md`: create a tenant in another zone
than the server's, see its today on the gauging page late in the evening,
mark a well down and read its hours, change the zone in Setup and see that
the event's time did not move.

## 15. As built

Built as designed, with these differences and additions.

- **One reader of the clock.** `TenantClock` is the only code that reads
  the clock; a test scans the source and fails on any other read. It
  answers "now" and "today" for the current tenant, and the server's for
  the host side.
- **The zone is remembered for a minute.** A server keeps each tenant's
  zone in memory for one minute. The server that saves a change forgets it
  at once; another server can go on using the old zone for up to a minute.
- **A tenant with no zone** uses the server's. ABP's own default for the
  setting ("UTC") is not read, so "not set" can be told from "set to UTC".
- **The setting** is ABP's own time zone setting, held per tenant. No table
  and no migration were added.
- **The repeated hour.** A time in the hour the clocks repeat in autumn is
  read as the first of the two. A time in the hour skipped in spring is
  read as if the clocks had not yet moved.
- **Back on.** A back-on time is refused when the real hours since the well
  went down are zero or less, which the clock times alone cannot show on
  the night the clocks go back.
- **Too far ahead.** The refusal names the tenant's time and zone: "That
  time has not come yet. It is 9:12 PM CST."
- **The downtime report** takes its "% of range down" from the real hours
  in the range, so a range across a clock change is not out by an hour.
- **Reports.** The result carries the run moment in UTC and as text in the
  tenant's zone ("Dec 11, 2026 9:12 PM CST"). The screen, the printed
  header and the Excel file show the text. The wording stays "Run", not
  the mockup's "Ran".
- **The browser** learns the zone from the application configuration
  (`extraProperties.timeZone`) and works out today, this month and now in
  it. With no zone, or a name the browser does not know, it uses the
  device's clock as before. This also ends the old fault where "this
  month" was the UTC month.
- **Under a time field** the zone is the field's own help line ("Central
  time (Chicago)"), tied to the field for screen readers. The drilling
  day's start time says it at the end of its help.
- **Choosing a zone.** "Other…" lands on the first zone that is not one of
  the seven. The tenant dialog cannot be saved until the list of zones has
  loaded.
- **The tenant list** also carries the server's zone, to say what a tenant
  with none set is running on.
- **Existing tenants** are not given a zone by an upgrade: they show as not
  set and use the server's, which is what they used before. The Setup page
  offers **Set the time zone**.
- **Tests stop the clock** with `TestClock.At(utc)` and set a tenant's zone
  with `SetZoneAsync`.

Not built: a zone per user, lease or well; converting dates already
entered; showing a time in the reader's own zone beside the tenant's.
