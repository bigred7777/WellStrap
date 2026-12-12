# Stage 19 mockups: a permission to change well status only

Drawn before building. The design is
`docs/superpowers/specs/2026-12-12-wellstrap-stage-19-status-permission-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| A well's overview for a status-only user, and the Change status dialog with a refusal | [change-status.html](change-status.html) | ![Changing a well's status](images/change-status.png) |
| Setup, Lists, Statuses: which statuses a status-only user may set | [setup-status-tick.html](setup-status-tick.html) | ![Setup: the tick on a status](images/setup-status-tick.png) |
| The permission in a role, and the new Foreman starter role | [status-permission-role.html](status-permission-role.html) | ![The Change well status permission](images/status-permission-role.png) |

What they are meant to settle:

- A status-only user gets one button and three fields: date, status,
  comment. The well's battery, route and people cannot be touched.
- The list offers only the statuses ticked in Setup. Every status starts
  ticked.
- Someone with "Edit wells" sees what they see today.
- A new starter role, Foreman, holds the permission.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
