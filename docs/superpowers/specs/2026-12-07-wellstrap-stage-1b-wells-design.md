# WellStrap Stage 1B: Wells

**Status:** Draft for the owner's approval, 2026-12-07.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines its
stage 1B. Where the two disagree, this one wins.

## 1. Intent

After stage 1B a tenant can keep its list of wells in WellStrap: who operates
them, which lease they sit on, where they are, what state they are in, who
looks after them, and how that has changed over time. A new tenant can be
filled with believable demo data in one step, so the product can be shown and
tested before any real customer data exists.

Everything later (equipment, the schematic, gauging, production) attaches to
the records this stage creates, so the keys and relationships chosen here are
the ones the rest of the product lives with.

## 2. Goals, non-goals, anti-goals

**Goals**

- A well model that covers sidetracks and multiple completions without making
  the common case (one wellbore, one completion) any harder to use.
- A dated history of status and assignment for every completion, with the
  current state read from that history and stored nowhere else.
- Lists (statuses, classes, lift types, people, routes) that each tenant
  manages itself.
- A well list that stays fast at 5,000 wells, and a well overview page.
- A deterministic demo data generator.

**Non-goals for this stage**

- Equipment, perforations, cement, surveys, formations and the schematic
  (stage 2).
- Tanks, meters, gauges, run tickets, well tests and production (stages 3, 4).
- Restricting a user to some of a tenant's wells (now its own later stage; see
  section 9).
- Import from any other system. Maps. File attachments. Partner and
  working-interest breakdowns per partner. Metric units.

**Anti-goals**

- No names used as keys. Renaming an operator, a battery or a foreman must
  never touch another table.
- No state stored twice and reconciled afterwards.
- No business rules in database triggers or stored procedures.
- Nothing from the research data in the repository: no rows, no names, no
  identifiers. Only its shape informed this design.

## 3. What the study of the research data showed

A read-only study was made through a restricted connection. In summary:

- The chain operator, lease, well, wellbore, zone holds throughout, and most
  relationships are declared and clean.
- Well and wellbore are one-to-one in every case; about 99.5% of wells have a
  single zone.
- Status, class, lift type, battery and the responsible people sit on the zone
  and are copied to a history table on every change.
- Casing strings belong to the wellbore; tubing and rod strings belong to a
  zone. (Stage 2 depends on this.)
- The weak points are names used as keys, free-typed lookup values that drift
  from their lists, and a free-text field used as a grouping tag.

## 4. Approaches considered

| Question | Options | Chosen | Why |
|---|---|---|---|
| Well and wellbore | One merged table; two tables | Two tables, the first wellbore created automatically | Casing and the schematic belong to a wellbore; a sidetrack needs a second one. Costs one table that looks redundant until then. |
| Name of the producing interval | Zone; Completion | Completion | It is the regulatory term. The screen label is one constant and can be changed. |
| History | Current row plus a copied history row; one dated table | One dated table | Nothing to reconcile. Costs one index for "current state" queries. |
| Responsible people | Lists; links to user accounts | Lists | A foreman need not have a sign-in. Linking can be added without changing keys. |
| Per-user well restrictions | In 1B; later | Later, as its own stage | It touches every query in the product and deserves its own design. |
| Battery | Full; minimal; none | Minimal (name, operator, active) | A completion must point at a battery; the rest belongs to gauging. |

## 5. Data model

All entities belong to a tenant, live in that tenant's database (shared or
dedicated), have a generated identifier as their key, and carry ABP's full
audit fields (who created, changed or deleted the record, and when). Operators,
leases, wells, wellbores, completions and batteries are soft-deleted.

Depths and elevations are in feet. Coordinates are decimal degrees (WGS 84).

### 5.1 Core entities

**Operator**: Name (unique), labels for the tenant's own lease ID, well ID
and two auxiliary ID fields, Active.

**Lease**: Operator, Name (unique within the operator), Official name,
Regulatory ID, Company lease ID, Comments.

**Well**: Lease, Well number (unique within the lease), Official well number,
API number, State (two letters), County, Company well ID, Regulatory ID,
Auxiliary ID 1 and 2, Well group (optional, from a list), Comments.

- API number is optional. When present it is 10, 12 or 14 digits, stored
  without punctuation, and unique within the tenant by its first 10 digits.

**Wellbore**: Well, Number (1, 2, ... unique within the well), Name
(optional), Latitude, Longitude, Section, Block, Survey, Footage calls, General
location, Driving directions, Ground elevation, Kelly bushing height above
ground, Depth reference (KB, GL or DF), Total depth, Plug-back depth, Kick-off
point, End of curve, Horizontal (yes/no), Comments.

- Plug-back depth may not exceed total depth. Latitude and longitude are given
  together or not at all.

**Completion**: Wellbore, Number (unique within the wellbore), Name, Field
(from a list), Regulatory ID, Regulatory lease name, Regulatory well number,
Working interest, Net oil interest, Net gas interest, Oil gravity, Water
specific gravity, Gas specific gravity, Auxiliary ID 1 and 2, Comments.

- Interests are fractions from 0 to 1.

**Completion assignment**: Completion, Effective date, Status (required),
Class, Lift type, Battery, Area office, Superintendent, Foreman, Engineer,
Route, Comments.

- One row per completion per effective date. The row with the latest effective
  date is the completion's current state. Effective dates may not be in the
  future.
- A completion always has at least one assignment; the last one cannot be
  deleted.
- Changing anything in this group is done by adding a row with a new effective
  date, or by correcting an existing row. Both are available on screen and are
  labelled differently ("Record a change" and "Correct this entry").

**Battery** (minimal): Operator, Name (unique within the tenant), Active.

### 5.2 Lists

| List | Fields beyond Name, Active, Sort order |
|---|---|
| Completion status | Code (short, unique), Producing, Include in allocation, Injection reporting required |
| Completion class | Code (short, unique), Producing, Injection |
| Lift type | Code (short, unique) |
| Field, Area office, Superintendent, Foreman, Engineer, Route, Well group | none |

- The seven name-only lists share one table with a "kind" column. The three
  with flags have their own tables.
- An entry that is in use cannot be deleted, only made inactive. Inactive
  entries stay visible on records that use them and are not offered for new
  ones.
- Every new tenant starts with default statuses (Active, Shut-in, Temporarily
  abandoned, Plugged and abandoned, Sold), classes (Oil, Gas, Water injection,
  Water disposal, Water supply) and lift types (Flowing, Rod pump, ESP, Gas
  lift, Plunger lift, Progressing cavity pump). Tenants may change them.

### 5.3 Deletion rules

- An operator with leases or batteries, a lease with wells, and a battery in
  use by any assignment cannot be deleted.
- Deleting a well deletes its wellbores, completions and assignments with it,
  after a confirmation that names the well.
- The last wellbore of a well and the last completion of a wellbore cannot be
  deleted on their own.

## 6. Permissions

| Permission | Allows |
|---|---|
| Wells | See operators, leases, wells, batteries and lists |
| Wells: edit | Create and change wells, wellbores, completions and assignments |
| Wells: delete | Delete wells, wellbores and completions |
| Setup | Manage operators, leases, batteries and lists |
| Demo data | Load demo data into the tenant |

A tenant's administrator role is granted all five when the tenant is created.

## 7. Screens

**Well list.** One row per well: lease and well number, operator, API number,
county and state, and the current status, class, lift type, battery, route and
foreman of its completion. A well with more than one completion shows the first
by number and a count. Search by lease, well number or API number. Filters for
operator, status, class, lift type, route, foreman and state; a well matches if
any of its completions does. Paging, sorting and filtering happen on the server.

**New well.** One form that creates the well, its first wellbore, its first
completion and the first assignment together.

**Well overview.** Heading with lease and well number, API number and the
current status. Sections for identification, location, each wellbore, and each
completion with its current assignment and its history, newest first. Each
section is edited in a dialog. Adding a wellbore or a completion is an action
on this page.

**Setup.** Operators, leases, batteries, and one screen for the lists.

**Demo data.** A button under Setup, shown only to users with the permission.
It is refused if the tenant already has any well.

## 8. Demo data generator

- Creates one fictional operator with about 40 leases, 12 batteries and 300
  wells, spread over several states, with the tenant's default lists plus
  fictional fields, people and routes.
- Deterministic: the same tenant always gets the same data.
- Proportions (wells per lease, status mix, lift mix, share of wells with
  coordinates) follow the shape of the research data. No name, number or
  identifier comes from it. API numbers use real state and county codes with
  generated sequence digits and are marked as demo data in the well comments.
- Deliberately includes: a well with two completions, a well with a sidetrack
  (two wellbores), a completion with six status changes, an oil well converted
  to water injection, a well that moved battery, a plugged well, a well with
  no API number, and a well with no coordinates.

## 9. Changes to the parent design

- Stage 1B no longer contains "user assignments for row-level access". A new
  stage 5, "Access restrictions", is added for it. Until then every user in a
  tenant sees all of that tenant's wells, within their permissions.
- "Zone" is called "completion" throughout.
- The open item about an export script is replaced: the study was made through
  a read-only connection.

## 10. Tests

- Each rule in section 5 has a test that breaks it and expects a refusal.
- "Current state" is correct with one, several and out-of-order assignments.
- A user in one tenant cannot read or change another tenant's wells, in the
  shared tier and in the dedicated tier.
- The generator produces the same records twice and includes every case listed
  in section 8.
- The well list returns the first page of 5,000 wells with a filter and a sort
  within a time budget set in the plan.
- Screen tests for the list, the new-well form, the overview and the
  record-a-change dialog.

## 11. Left to the builder

Table and column names, index definitions, the layout of the screens within
the existing design, the generator's fictional names, and the split of the
work into tasks.

## 12. Calls made by the builder, for the owner to correct

- Class and lift type are part of the dated assignment, because wells are
  converted and lift methods change. Interests and gravities are not dated in
  this stage.
- The free-text grouping tag becomes a single optional "Well group" list.
- County is free text in this stage; a reference list of counties can follow.
- Company logos and map files are left out until file storage is designed.
- Effective dates in the future are not allowed.
