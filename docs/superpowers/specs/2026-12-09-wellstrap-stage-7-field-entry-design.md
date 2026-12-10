# WellStrap Stage 7: Field entry and starter roles

Part of the WellStrap design (`2026-12-07-wellstrap-design.md`). This covers
stage 7. Where they disagree, this document is right for stage 7.

Mockups: `docs/mockups/stage-7/`.

## 1. Intent

A pumper enters what they measure in the field. In WellStrap today two of
those things, a well's fluid levels and the directions to a location, can
only be entered by someone who may edit the whole well: casing, perforations
and all. So an operator has to choose between a pumper who cannot enter a
fluid level and a pumper who can change the casing record. After stage 7
there is a narrower permission for field entry on wells, and a new tenant
starts with a few sensible roles instead of only an administrator.

## 2. Goals, non-goals, anti-goals

**Goals**

- A permission, "Enter field readings on wells", that allows fluid levels to
  be added, changed and deleted, and a wellbore's general location and
  driving directions to be changed. Nothing else on a well.
- Anyone who may edit wells can still do all of that. Nothing changes for
  existing users.
- A new tenant has four roles besides `admin`: Pumper, Engineer, Production
  clerk, Read only.
- An existing tenant gains the starter roles it does not already have by
  name, once. A role that exists is never touched.

**Non-goals**

- Separating well status and assignment changes from "Edit wells".
- Field-level permissions (who may edit total depth, say).
- Run times, downtime, pumping unit inspections: features, not permissions.
- A screen for managing starter roles. They are ordinary roles.

**Anti-goals**

- A holder of the new permission changing anything on a well beyond fluid
  levels and the two location fields, through the screens or the API.
- An upgrade that changes what any existing role or user may do.
- An upgrade that brings back a starter role a tenant deleted.

## 3. What the study of the research data showed

Its roles are built from about 300 separately grantable items, down to
single fields. Twelve roles exist. The Pumper role, held by seven users,
may enter battery production, well tests, injection, run times, fluid
levels, downtime and pumping unit inspections; may view wells and everything
downhole; and may edit exactly two wellbore fields, general location and
driving directions. It has no setup, no closing of periods, and no edit of
downhole records or well status. The most-used role combines the pumper's
entry rights with edit of downhole records. Two roles exist only to change
well status, one of them restricted to certain statuses.

WellStrap keeps its coarser grain and adds the one split the Pumper role
needs today.

## 4. Decisions

1. One new permission under Wells: `WellStrap.Wells.FieldEntry`, labelled
   "Enter field readings on wells".
2. It covers fluid levels (add, change, delete) and a wellbore's general
   location and driving directions.
3. "Edit wells" still covers those things; "Delete wells" still allows
   deleting a fluid level. The new permission is a narrower way in.
4. Four starter roles: Pumper, Engineer, Production clerk, Read only.
5. Existing tenants get the missing ones at upgrade, once per tenant.
6. Starter roles are ordinary roles afterwards: they can be changed, renamed
   or deleted, and are not restored.
7. Status changes, run times, downtime and pumping units are left out.

## 5. Approaches considered

- **A narrower permission beside Edit (chosen).** One new permission; three
  fluid-level methods and one new location method accept either it or the
  wider one. Small, and existing roles behave as before.
- **Move fluid levels under Gauging → Enter.** No new permission, but a
  fluid level is a record on a well and is entered on the well's page;
  someone with gauging rights and no well rights could not reach it, and an
  engineer with well rights and no gauging rights would lose it.
- **Split Edit wells into several permissions now** (downhole, status,
  identification, field entry). Closer to the research data, but it changes
  what every existing role means and needs a migration of grants. Left for
  when status changes are separated.

## 6. The rule

| Action | Allowed with |
|---|---|
| Add or change a fluid level | Field entry, or Edit wells |
| Delete a fluid level | Field entry, or Delete wells |
| Change a wellbore's general location and driving directions | Field entry, or Edit wells |
| Anything else on a well | As today |

All of it stays inside the user's access (stage 5): a limited pumper enters
fluid levels only on wells they can see.

The location change is a new, separate action. The existing "edit wellbore"
action still needs Edit wells and still carries every field.

## 7. Starter roles

| Role | Wells | Gauging | Production | Other |
|---|---|---|---|---|
| Pumper | View, field entry | View, enter | View | |
| Engineer | View, edit, delete (field entry with it) | View | View | |
| Production clerk | View | View, enter, close periods | View | |
| Read only | View | View | View | |

None holds Setup, Demo data, or user and role management. `admin` is as
before and holds everything, the new permission included.

A new tenant gets all four when it is created. At upgrade, each existing
tenant that has not been offered them gets those whose names are free, and
the tenant is marked as offered. Role names are matched without regard to
case. A tenant's existing "Pumper" is left exactly as it is.

## 8. Screens

- **Fluid levels tab.** "Add a fluid level" and each row's Edit are shown to
  holders of Field entry or Edit wells; Delete to holders of Field entry or
  Delete wells. Unchanged for everyone else.
- **Overview, wellbore card.** A holder of Field entry who cannot edit wells
  sees a **Location** button where others see **Edit**. It opens a small
  dialog with general location and driving directions only. A holder of
  Edit wells keeps the full Edit dialog, which already has both fields.
- **Roles.** The permission appears under Wells in a role's permissions.
  The four starter roles are listed like any other.
- No new pages and no navigation changes.

## 9. API

- `POST/PUT/DELETE` on fluid levels: unchanged routes, wider authorisation.
- New: change a wellbore's location, taking general location and driving
  directions and returning the well overview.
- Both go through the access scope and the guard test like every other
  method.

## 10. Demo data

None. The guide gains a step: sign in as a user holding the seeded Pumper
role and check what can and cannot be changed.

## 11. Testing

- With Field entry and without Edit wells: fluid levels can be added,
  changed and deleted; the location can be changed; editing a wellbore,
  a string, a perforation or a survey, and recording a status change, are
  refused.
- With Edit wells and without Field entry: everything works as before.
- With neither: every one of these is refused.
- A limited user with Field entry is refused on a well outside their access.
- A new tenant has the four roles with exactly the permissions in section 7,
  on both tenant tiers.
- Upgrade: a tenant with its own "pumper" keeps it unchanged and gains the
  other three; running the upgrade again adds nothing; a starter role
  deleted afterwards is not restored.
- Screens: the Fluid levels buttons and the Location button appear for the
  right holders; the Location dialog sends only the two fields.

## 12. Left to the builder

- Where "offered" is recorded per tenant.
- The route's exact shape for the location change.
- Whether the Location dialog is a new component or a mode of the existing
  wellbore dialog, provided only the two fields can be sent.

## As built

Where this section and the ones above disagree, this section is right.

- The location change is `PUT /api/app/wells/{id}/wellbore-location/{wellboreId}`.
  Blank text is stored as nothing.
- "Offered" is a tenant setting, `WellStrap.StarterRolesOffered`, kept on
  the server.
- The starter roles' permissions are named in the domain layer as text; a
  test holds them equal to the permission constants.
- The Location dialog is its own component. Both fields are single-line,
  as they are in the full wellbore dialog.
- Someone holding both Edit wells and field entry sees Edit on the wellbore
  card and no Location button.
- The host has no starter roles.

