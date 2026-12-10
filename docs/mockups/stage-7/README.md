# Stage 7 mockups: field entry and starter roles

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-7-field-entry-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| What a pumper can change on a well | [field-entry.html](field-entry.html) | ![What a pumper can change on a well](images/field-entry.png) |
| Starter roles and the new permission | [starter-roles.html](starter-roles.html) | ![Starter roles](images/starter-roles.png) |

What they are meant to settle:

- A holder of "Enter field readings on wells" gets the Fluid levels buttons
  and a Location button on the wellbore card, and no other change buttons
  on a well.
- The Location dialog has two fields and sends only those.
- Which permissions each starter role holds.
- Where the new permission sits among a role's permissions.

What was built differently:

- Driving directions is a single-line field, as in the full wellbore dialog,
  not a multi-line box.
- The Fluid levels columns are the existing ones (date, depth to fluid,
  kind, stable, comments); the mockup's casing pressure column does not
  exist.
- The Roles page lists role names only, as the mockup's caption says.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
