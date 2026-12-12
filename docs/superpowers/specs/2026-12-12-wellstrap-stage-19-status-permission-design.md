# WellStrap stage 19: a permission to change well status only

Date: 2026-12-12. Status: built; see section 13.
Mockups: `docs/mockups/stage-19/`.

## 1. Intent

In the field, the person who decides a well is shut in is often not the
person trusted to move it to another battery or route. Today both need
"Edit wells". The research data has roles that may change a well's status
and nothing else, one of them limited to certain statuses. This stage adds
that: a permission to record a new status for a completion, and a way for
a tenant to say which statuses it covers.

## 2. Goals, non-goals, anti-goals

Goals
- A permission, "Change well status", that lets its holder record a new
  status from a date, with a comment.
- A tick on each status saying whether the permission may set it.
- A small dialog for it on the well's overview.
- A starter role that holds it.

Non-goals
- No per-user list of statuses. One list per tenant.
- No change to "Edit wells", to marking a well down, or to what a status
  change does to allocation.
- Correcting or deleting a history row stays with "Edit wells".

Anti-goals
- A status-only user moving a well: the battery, route, foreman and every
  other assignment value must be out of their reach, whatever a request
  says.
- A status-only user losing sight of the well they just changed (a status
  change cannot do that, since access does not depend on status).

## 3. Constraints

- The every-service-method guard must list the new method as scoped to a
  well.
- A status change made this way goes through the same domain call as a
  full change, so its date rules and its effect on allocation are the same
  by construction.
- One new column on the status table, so one migration, with existing rows
  set to ticked.
- No real agency, form or state is named.

## 4. Approaches

- **A permission of its own, and a tick on each status (chosen).** Clear
  to grant, and the tenant decides once which statuses it covers.
- **Fold it into "Field entry".** No new permission, but every pumper could
  then change status, which the research data's roles do not allow.
- **A list of statuses per user.** Closest to the research data, where two
  users had such a list. More screens and more to keep right for a
  distinction a tenant-wide tick covers for nearly everyone.

## 5. The permission

`WellStrap.Wells.Status`, shown as "Change well status", a child of Wells
between "Enter field readings on wells" and "Edit wells". It is separate
from Edit: a role with Edit needs nothing more, because the existing
"Record a change" already covers status.

## 6. Changing a status

A new call on the wells service: change the status of a completion.

- Input: the date it takes effect, the status, a comment.
- Allowed to holders of "Change well status" or "Edit wells".
- The well must be within the caller's access (as for every well call).
- The server reads the row in force on the given date, copies every value
  from it, replaces the status and the comment, and records the change
  through the same domain method the full dialog uses. Nothing else in the
  request can change anything else.
- For a caller without "Edit wells", the status asked for must be ticked
  "may be set by someone who can only change status". If it is not, the
  call is refused in words: "{Status}" cannot be set with the Change well
  status permission. The status the completion is in now does not matter.
- A caller with "Edit wells" may set any status this way too.
- Date rules, the effect on allocation and on closed days are whatever the
  full change does.

## 7. The tick on a status

`CompletionStatus` gains `StatusOnlyMaySet`, true by default and true for
every existing row. It is shown as a column on the Statuses list in Setup
and as a tick in the status dialog, with the other switches. An inactive
status is not offered to anyone, as now.

## 8. The screen

On the well's overview, in each completion's "Status and assignment" card:

- With "Edit wells": "Record a change", as now. No second button.
- With "Change well status" and not "Edit wells": "Change status". It opens
  a dialog titled "Change status · {well}" with From (today in the
  tenant's zone), Status (active statuses that are ticked, and not the
  current one), Comments. A refusal shows its sentence in the dialog.
- With neither: no button, as now.

History rows show no Correct or Delete without "Edit wells", as now.

## 9. Starter roles

A fifth starter role, **Foreman**: what Pumper holds, and "Change well
status". The Engineer role gains the permission too, for clarity, though
"Edit wells" already covers it. New tenants get both. An existing tenant
gains Foreman once if the name is free, by the rule the other starter
roles follow; roles that already exist are not changed.

(The decisions for this stage said "Foreman gets it". There was no Foreman
starter role; this adds one.)

## 10. Testing

- The call: changes only the status and comment; every other value equals
  the row in force, even when the request carries other fields; needs one
  of the two permissions; is refused outside the caller's access as "not
  found"; refuses an unticked status for a status-only caller and allows
  it with "Edit wells"; allows leaving an unticked status; redoes
  allocation as a full change does.
- The tick: defaults to true; saved and listed; the migration sets
  existing rows to true.
- The guard and the route table include the new method and route.
- Starter roles: Foreman exists in a new tenant with the right
  permissions; an existing tenant's roles are not altered.
- React: the right button for each mix of permissions; the dialog offers
  only ticked, active statuses; sends date, status and comment only; shows
  a refusal; the Setup list and dialog show and save the tick.

## 11. Left to the builder

- The route's exact shape, and whether the dialog reuses parts of the full
  assignment dialog.
- The wording of the column header if "Status-only users may set" is too
  long for the table.

## 12. Guide

A step in `docs/operations/first-run.md`: give a user the Foreman role,
change a well's status as them, see that the battery and route did not
move and that no other button is offered; untick a status in Setup and see
it leave their list.

## 13. As built

Built as designed, with these differences and additions.

- **The call** is `POST /api/app/wells/{id}/change-status/{completionId}`
  with a date, a status and a comment. Its input has no other field, so a
  request cannot carry a battery or a route at all.
- **Which row is carried.** A status change may be dated wherever a full
  change may: today or any earlier date not already used. It carries the
  values of the row in force on that date, which is not always the latest
  row.
- **Before the first record.** A date earlier than the completion's first
  record is refused ("A status can be changed only from a date on or after
  the completion's first record"), because there is nothing to carry.
  Someone with "Edit wells" can still record a full change there.
- **The dates rule in the mockup** ("must be dated after the one in
  force") does not exist in the product. The real refusals are the full
  change's: a date in the future, and a date that already has an entry.
- **The tick** is `StatusOnlyMaySet` on a status, on by default. The
  migration `AddStatusOnlyMaySet` adds the column with every existing
  status ticked. A save that does not send the field leaves it ticked.
- **The Setup column** shows "Yes" or nothing, like the list's other
  yes-or-no columns, where the mockup showed "No".
- **The dialog** starts with no status chosen. It offers the active
  statuses other than the one the completion is in; for someone without
  "Edit wells", only those that are ticked.
- **Starter roles.** Foreman is a pumper's permissions and "Change well
  status". Engineer holds the permission in new tenants. A tenant's record
  of the roles it was offered is now the list of their names, so an
  existing tenant is offered Foreman once and only Foreman: a role it
  deleted earlier does not come back, a role it already has named Foreman
  is left as it is, and its Engineer role is not changed.
- **Access.** The call answers "not found" for a well outside the caller's
  access, like every well call. A status change cannot move a well out of
  anyone's access, so there is no "leaves your access" question.

Not built: a list of statuses per user; a status-only way to correct or
delete a history entry.
