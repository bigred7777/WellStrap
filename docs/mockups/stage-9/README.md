# Stage 9 mockups: well events and downtime

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-9-well-events-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| Events on a well, and marking it down | [well-events.html](well-events.html) | ![Events on a well](images/well-events.png) |
| The Events page | [events-page.html](events-page.html) | ![The Events page](images/events-page.png) |
| One event, and what downtime does to a day | [event-and-allocation.html](event-and-allocation.html) | ![One event and a day's allocation](images/event-and-allocation.png) |

What they are meant to settle:

- A well has an Events tab, and a well that is down says so in its heading
  on every tab.
- A pumper marks a well down and back on with one button and a small
  dialog: a time, a reason, a comment.
- The Events page opens on the wells that are down now, longest first.
- One event shows what happened, what failed, and a day-by-day log.
- A well that was down for part of a day shares by its test rate reduced by
  the part of the day it was down, and the wells still add up to the
  battery. The worked example is the rule.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
