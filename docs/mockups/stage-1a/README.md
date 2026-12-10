# Stage 1A mockups: tenants, users and roles

Drawn after the stage was built, from the built screens, so that every stage
has its screens on record in the same form. The design is
`docs/superpowers/specs/2026-12-07-wellstrap-design.md`.
All names and numbers are fictional demo data.

| Screen | Mockup | Picture |
|---|---|---|
| Tenants, and creating one | [tenants.html](tenants.html) | ![Tenants](images/tenants.png) |
| Users, roles and permissions | [users-and-roles.html](users-and-roles.html) | ![Users and roles](images/users-and-roles.png) |

What they show:

- The host administrator keeps the tenants: shared in the central database, or
  dedicated in a database of their own.
- A connection string's password is never shown.
- Each tenant keeps its own users and roles, and a role is a set of ticked
  permissions.

Where a built screen differs from its mockup, the built screen and its tests
are right.
