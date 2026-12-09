# Stage 5 mockups: access restrictions

Drawn before building, to settle what each screen shows. The design is
`docs/superpowers/specs/2026-12-09-wellstrap-stage-5-access-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| Users, and the Access dialog | [users-access.html](users-access.html) | ![Users and the Access dialog](images/users-access.png) |
| What a limited user sees | [limited-view.html](limited-view.html) | ![What a limited user sees](images/limited-view.png) |

What they are meant to settle:

- Being limited is an explicit choice on the user, shown on the Users list.
  "Limited: nothing assigned" stands out.
- The dialog says how many wells and batteries a selection reaches before it
  is saved.
- A limited user is told what they are limited to.
- A battery the user can see is shown whole; wells outside their access are
  named there without a link.
- Outside the access looks the same as "does not exist".

What was built differently:

- A limited user with nothing assigned sees the amber note above the pages'
  ordinary empty lists; it does not replace them.
- The note is on the Wells, Gauging, Well tests and Production lists, not on
  every page.
- The leave question is also asked when deleting a history row, a completion
  or a wellbore, and when moving a well to another lease.
- "Not found" for a well keeps its own page, with a line saying it may be
  outside your access; battery pages show the server's "not found" message.

Where a built screen differs from its mockup, the built screen and its tests
are right and the mockup is history.
