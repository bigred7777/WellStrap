# WellStrap Stage 5: Access restrictions

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 5. Where they disagree, this document is right for stage 5.

Mockups: `docs/mockups/stage-5/`.

## 1. Intent

Until now every user in a tenant sees all of that tenant's wells and
batteries, within their permissions. An operator with pumpers, foremen and
contract staff does not want that: a pumper should see the routes they run, a
foreman their wells, a non-operated partner one operator's wells. After stage
5 an administrator can limit a user to part of the tenant, and the limit holds
everywhere: lists, pages opened by address, entries and totals.

## 2. Goals, non-goals, anti-goals

**Goals**

- An administrator can switch a user to "only what is assigned" and assign
  operators, leases, routes, batteries, foremen and superintendents.
- A limited user sees and changes only wells and batteries inside that
  assignment, on every screen and through every API route.
- Users who are not limited are unaffected, including after the upgrade.
- A limited user can tell that they are limited, and to what.

**Non-goals**

- Limiting by area office, engineer, well group, status or single well.
- Different limits for seeing and for changing.
- Limiting Setup screens (operators, leases, batteries, lists) for a user who
  holds the Setup permission.
- Limits that follow a well's history rather than where it is today.
- Demo users.

**Anti-goals**

- A limit that only hides things in the browser while the server still
  answers.
- A user ending up with everything visible because their last assignment was
  removed.
- A new endpoint added later that forgets the limit and nobody notices.
- A battery sheet that does not add up because some of its wells were hidden.

## 3. What the study of the research data showed

Structure and counts only, read through the read-only connection.

- Access there is a union of grants of eleven kinds. A user sees every well
  any grant reaches; with no grants, none.
- Wells are matched on their current values (present route, foreman, battery),
  not on history. A well is seen if any of its zones is.
- Most users hold one kind of grant. Route is by far the commonest, then whole
  operator, superintendent, foreman and battery. The other six kinds have a
  handful of users between them.
- Batteries are reached directly, through their own route and operator, and
  through the wells that flow to them.
- The database does not apply the limit: the application's queries did.

## 4. Decisions

| # | Decision | Chosen |
|---|---|---|
| 1 | Who is limited | Nobody, until an administrator switches a user to "only what is assigned". An explicit switch, not the presence of assignments. |
| 2 | Kinds of assignment | Operator, lease, route, battery, foreman, superintendent. |
| 3 | Current or historical | Current. A well is in when any of its completions matches today. |
| 4 | Batteries | Assigned directly, on an assigned route, of an assigned operator, or one that a well the user can see flows to today. |
| 5 | Inside a battery | The whole sheet: gauging, tests and the production month show every well on a battery the user can see. Wells outside the user's own assignment appear by name, without a link. The injection sheet lists only the user's wells. |
| 6 | Seeing and changing | One scope for both. Permissions still decide what may be done inside it. |
| 7 | Enforcement | On the server, on every read and write. Outside the scope answers "not found". A test walks every API route as a limited user. |
| 8 | Totals and counts | Count only what the user sees. |
| 9 | Setup screens | Not limited for a holder of the Setup permission. |
| 10 | Who manages it | Whoever may edit users. Nobody changes their own limit. No role bypasses it. |
| 11 | Creating and moving wells | Creating a well outside one's own scope is refused. A change that moves a well out of it is allowed after a confirmation. |
| 12 | Demo data | No demo users. The guide walks through limiting a user. |

One point differs from what was picked in conversation, for approval here:
decision 10 said "a new Access section of the user dialog". This design makes
it an **Access** action on the user's row that opens its own dialog. The user
dialog saves through the identity service and the access through WellStrap's
own; one dialog with two saves can half-succeed, and two dialogs cannot.

## 5. Approaches considered

- **A filter built into the data layer** (a global query filter on wells and
  batteries, like the tenant filter). Nothing can forget it, but the limit is
  not one column: it runs through leases, current assignments and batteries,
  it must be off for calculations that need a whole battery, and "whole sheet
  for a visible battery" (decision 5) needs wells the filter would hide. Too
  blunt. Rejected.
- **A scope service that every application service asks.** Each service says
  what it is opening ("this well", "this battery", "the wells list") and the
  scope answers or refuses. Calculations in the domain do not ask and always
  see whole batteries. The risk is a service that forgets to ask, which the
  route-walking test (section 9) exists to catch. **Chosen.**
- **Limit in the browser only.** Not a limit. Rejected.

## 6. The rule

A user is either **unlimited** (the default) or **limited**. A limited user
holds a set of assignments, each one operator, lease, route, battery, foreman
or superintendent.

**Wells.** A limited user can see a well when any of these holds:

1. its lease is assigned;
2. its lease's operator is assigned;
3. for any of its completions, the assignment in force today names an
   assigned route, battery, foreman or superintendent.

"In force today" is the completion's latest history row dated today or
earlier. A plugged well still has one, so it stays with whoever had it. A
well with no completions is reached only through its lease or operator.

**Batteries.** A limited user can see a battery when any of these holds:

1. it is assigned;
2. its route is assigned;
3. its operator is assigned;
4. a well the user can see has a completion that flows to it today.

**Everything else follows from those two.**

- A well's pages (overview, history, strings, schematic, tests, injection,
  production) need the well.
- A battery's pages (gauging sheet, equipment, test sheet, production month,
  close and recalculate) need the battery, and then show all of it.
- On a battery's pages a well the user cannot otherwise see is named and has
  no link. Entering a test for it on the battery's test sheet is allowed: the
  sheet is the battery's.
- The injection sheet is by well, not by battery: it lists and saves only
  wells the user can see.
- Lists of leases and batteries used for filters and pickers show only those
  with something the user can see, unless the user holds Setup.
- A limited user with no assignments sees nothing, and is told so.

**Changes at the edge.**

- Creating a well, or adding a completion, whose result the user could not
  see is refused: "You can only add wells inside your own access."
- Recording or correcting a change that would take a well out of the user's
  scope (a new route, battery, foreman or superintendent) is refused the first
  time with a code the screen turns into a question: "After this change the
  well will no longer be in your access. Save anyway?" Saying yes sends the
  same change with the confirmation and it is saved.
- Deleting a route, foreman, superintendent, battery, lease or operator that
  users are assigned to removes those assignments. The users stay limited.

## 7. Records

Two tables in the tenant's own data, both tenant-scoped.

- **User access**: one row per user who has ever been limited. User id
  (unique), limited or not.
- **User access assignments**: user id, kind (operator, lease, route, battery,
  foreman, superintendent), the id of the thing. Unique on all three.

Switching a user back to unlimited keeps their assignments, so switching on
again restores them.

## 8. Screens

Mockups are in `docs/mockups/stage-5/`.

**Users** gains an **Access** column: "Everything", or "Limited: 2 routes, 1
foreman", or "Limited: nothing assigned" in amber. Each row gains an
**Access** action for someone who may edit users. It is absent on one's own
row.

**Access dialog.** A choice between "Everything in this tenant" and "Only
what is assigned". With the second, six pickers (operators, leases, routes,
batteries, foremen, superintendents), each a searchable multi-select of the
tenant's own entries. Under them a live line: "This reaches 48 wells and 3
batteries", worked out by the server from the selection before saving.
Saving with nothing assigned asks first: "This user will see no wells."

**For a limited user.**

- A quiet line on the Wells list: "Your access is limited to: North Loop,
  South Loop (routes)." With nothing assigned, the lists are empty and say
  "Nothing has been assigned to you yet. Ask an administrator."
- Opening an address outside the scope shows the same "not found" page as an
  address that does not exist.
- On battery pages, wells outside the scope are plain text.
- The confirmation described in section 6 when a change would move a well
  out.

## 9. Enforcement and its test

- `AccessScope` (domain service) answers for the current user: limited or
  not; a filter for well queries; the set of visible battery ids; `can see
  this well`, `can see this battery`; and "would this well be visible with
  these values".
- Application services ask it. A refusal is an entity-not-found error, so the
  API answers 404, the same as for an id that does not exist.
- Domain calculations (gauging, allocation, injection) never ask.
- **The route walk.** The route test already lists every API route. A new
  test signs in as a limited user with nothing assigned, in a tenant with
  demo wells, and calls every route that takes a well, completion, battery
  or tank id with a real id from that tenant. Every one must answer 404 (or
  403 where the permission is missing), and every list must come back empty.
  A route added later without a decision fails the test until it is listed as
  either scoped or deliberately open (Setup, demo data, lookups).

## 10. API

- `GET /api/app/user-access` – every user who is limited, with counts by
  kind, for the Users page.
- `GET /api/app/user-access/{id}` – one user's switch and assignments.
- `PUT /api/app/user-access/{id}` – replace them. Refused for one's own id.
- `POST /api/app/user-access/preview` – how many wells and batteries a
  selection reaches.
- `GET /api/app/user-access/mine` – the current user's own limit, named, for
  the line on the Wells list. Needs no permission beyond being signed in.

The first four need the permission to edit users.

## 11. Permissions

None added. Managing access needs the existing permission to edit users. The
limit is not a permission and no role lifts it.

## 12. Demo data

Nothing new is loaded. The guide step creates a user, limits them to two demo
routes, signs in as them and checks: the well count, a well opened by address
that is outside, a battery sheet with a foreign well named without a link, a
move off the route with its confirmation.

## 13. Testing

- The rule: each of the six kinds reaches the right wells; a well with two
  completions on different routes; a well with no completions; a plugged
  well; a well that moved yesterday; batteries by each of the four ways.
- Unlimited users see exactly what they saw before.
- Limited with nothing assigned sees nothing.
- Every service: inside answers, outside is not found, lists and totals are
  filtered. Tests, injection and production as section 6 says.
- Create outside is refused; a move out needs the confirmation; a move in by
  someone else makes the well appear.
- Deleting an assigned route removes the assignment and leaves the user
  limited.
- One's own access cannot be changed. Managing needs the permission.
- Both tenant tiers; one tenant's assignments invisible to another.
- The route walk (section 9).
- Screens: the Users column and dialog, the preview line, the empty-handed
  warning, the limited user's line and empty state, names without links.

## 14. Left to the builder

- How the scope is carried through a request (worked out once per request).
- Whether well filters are expressed as subqueries or as id sets.
- The picker component, provided it is keyboard-usable and searchable.
- Removing a deleted user's access rows.

## As built

Where this section and the ones above disagree, this section is right.

- A change cannot be dated in the future, so "in force today" is simply a
  completion's latest history row.
- Adding a completion can only widen what reaches a well, so it is never
  refused. The leave question is asked for: recording or correcting a
  change, deleting a history row, deleting a completion or a wellbore, and
  moving a well to another lease.
- A lease is offered to a limited user when it is assigned, belongs to an
  assigned operator, or holds a well they can see. A lease's well count is
  the count of their wells.
- The operators list is not filtered.
- A well's own production names the batteries it used to flow to, including
  ones the user cannot open.
- The guard is a test over the application service methods rather than over
  HTTP routes. It builds each method's input, calls it as a limited user
  with nothing assigned, and accepts "not found" only when it names the very
  record it was given.
- The scope is worked out on each ask and is not cached.
- A deleted user's access rows are left behind; they are harmless and are
  not listed.
- The note for a limited user is on the Wells, Gauging, Well tests and
  Production lists.

