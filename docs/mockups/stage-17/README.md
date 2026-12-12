# Stage 17 mockups: time zones

Drawn before building. The design is
`docs/superpowers/specs/2026-12-12-wellstrap-stage-17-time-zones-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| The tenant list with its zones, and choosing a zone when a tenant is created | [tenant-time-zone.html](tenant-time-zone.html) | ![A tenant's time zone](images/tenant-time-zone.png) |
| Setup, Time zone: what it shows, an organization with none set, and changing it | [setup-time-zone.html](setup-time-zone.html) | ![Setup: time zone](images/setup-time-zone.png) |
| Where the zone shows: a time field, hours down, today on the gauging page, a report's "ran" time | [times-in-the-zone.html](times-in-the-zone.html) | ![Times in the zone](images/times-in-the-zone.png) |

What they are meant to settle:

- One zone for each tenant, chosen from a short list of named zones, with
  "Other…" for the rest.
- A tenant made before this stage has no zone set and runs on the server's
  clock, and the pages say so.
- Changing the zone moves no date or time that was entered. The dialog says
  that before saving.
- Where a time is typed, the zone's name is under the field.
- "Today" and "now" come from the tenant's clock, not the device's and not
  the server's.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
