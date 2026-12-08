# WellStrap Stage 2A: Well detail

**Status:** Draft for the owner's approval, 2026-12-07.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines the
first half of its stage 2. Where the two disagree, this one wins.
**Builds on:** stage 1B (`2026-12-07-wellstrap-stage-1b-wells-design.md`).

## 1. Intent

After stage 2A a tenant can record what is in the ground for each well: the
hole that was drilled, the casing and cement that line it, the perforations,
the tubing and rods run into it, anything set or lost in it, the formation
tops, and fluid levels. Each record carries the depths and dates the schematic
needs, so stage 2B can draw the well as it stands today or as it stood on any
earlier date, from these records alone.

## 2. Goals, non-goals, anti-goals

**Goals**

- A string (casing, liner, tubing, rods) is an ordered list of components; the
  depth of every component follows from the string's top depth and the lengths
  above it, and is never typed in or stored.
- Strings, perforations and plugs are dated, so the state of the wellbore on
  any date can be read back.
- Partial data is normal. A well with only casing recorded, or a component
  with no diameter, saves without complaint.
- The component and plug types a tenant chooses from are its own lists.
- The demo data covers these records, including the awkward cases.

**Non-goals for this stage**

- Drawing the schematic (stage 2B).
- Directional surveys and a true well path (a later stage; see section 9).
- Pipe tallies, failure and workover reports, pumping-unit data, attachments.
- Metric units.

**Anti-goals**

- No pseudo-components that shift depths, and no negative lengths.
- No free-typed type names that drift from their list.
- Nothing from the research data in the repository. Only its shape informed
  this design.

## 3. What the study of the research data showed

- Component depths there are recomputed on every read from lengths, the
  kelly-bushing height, and two pseudo-parts that move the top of the string.
  Liner tops rely on one of those pseudo-parts.
- Strings are dated; most wellbores have one of each type, some up to fifteen.
- Fewer than half of the wellbores have casing, hole sizes, cement or
  perforations recorded, and about 1% of pipe rows lack a length or diameter.
- Plug and junk types were typed by hand and no longer match their list.

## 4. Approaches considered

| Question | Options | Chosen | Why |
|---|---|---|---|
| Where a string starts | Pseudo-components; a top-depth field | A top-depth field | A liner's top is one number. Depths become a running total with no special cases. |
| Component depths | Stored; computed | Computed | One source of truth. Changing a length moves everything below it at once. |
| History | Overwrite; dated strings | Dated: run date and pulled date | The schematic for a past date needs it, and pulling jobs are the common edit. |
| Perforation status | A typed status; dates | Dates opened and closed | "Open on a date" follows from the dates and cannot contradict them. |
| Checks on depths and sizes | Refuse the save; warn | Warn | Records arrive incomplete and out of order. A refusal would block honest entry. |
| Fluid levels | This stage; later | This stage | Small, and the schematic draws the latest one. |

## 5. Data model

All entities belong to a tenant, live in that tenant's database, have a
generated identifier as their key, and carry ABP's audit fields. Depths are
measured depths in feet from the wellbore's depth reference. Diameters are
inches. Weights are pounds per foot.

### 5.1 Strings

**String type** (tenant list): Code, Name, Kind (Casing, Liner, Tubing or
Rods), Active, Sort order. Defaults: Conductor casing, Surface casing,
Intermediate casing, Production casing, Production liner, Tubing, Rods.

**Component type** (tenant list): Name, Kind (the string kind it belongs to),
Main pipe (yes for the joints of pipe or rod that make up most of the string),
Active, Sort order. Each tenant starts with generic types for each kind, for
example casing, float collar, float shoe, guide shoe, stage tool, liner hanger;
tubing, seating nipple, tubing anchor, packer, mud anchor, perforated nipple,
bull plug, ESP pump, ESP motor; rods, pony rods, polished rod, sinker bars,
insert pump.

**String**: Wellbore, Completion, String type, Run date, Pulled date, Top
depth (default 0), Comments.

- Casing and liner strings belong to the wellbore and have no completion.
  Tubing and rod strings belong to a completion of that wellbore.
- Pulled date, when given, is on or after the run date. Neither is in the
  future.
- For one owner (wellbore or completion) and one string type, the periods in
  the hole (run date to pulled date) do not overlap. Running a new tubing
  string therefore requires the previous one to have a pulled date.
- "In the hole on a date" means run on or before it and not pulled, or pulled
  after it.

**String component**: String, Sequence (top to bottom), Component type,
Quantity (1 or more), Length (total for the row, 0 or more), Outside diameter,
Inside diameter, Weight, Grade, Connection, Coating, Manufacturer, Model,
Serial number, Comments.

- The component type's kind matches the string type's kind (a liner string
  takes casing component types).
- Inside diameter, when given, is smaller than outside diameter.
- Length is required; 0 is allowed for items that add no length.
- **Computed, never stored:** a component's top is the string's top depth plus
  the lengths of the components above it; its bottom is its top plus its own
  length. The string's bottom (its setting depth) is the last component's
  bottom.
- Components can be reordered. A string can be created as a copy of another
  string's components, for the common case of pulling and re-running.

### 5.2 Other downhole records

**Hole section**: Wellbore, Top, Bottom, Diameter, Comments. Bottom is deeper
than top. Sections of one wellbore do not overlap.

**Cement job**: Wellbore, String (optional: the casing or liner it cemented),
Top, Bottom, How the top was determined (tenant list; defaults Circulated,
Calculated, Cement bond log, Temperature survey, Estimated), Job date,
Comments. **Stages** under it: Sequence, Lead or tail, Sacks, Cement class,
Slurry weight, Yield, Comments.

**Perforation**: Completion, Top, Bottom, Date opened, Date closed, Open hole
(yes/no), Shots per foot, Total shots, Hole diameter, Gun type, Name,
Comments. Bottom is at or below top. Date closed is on or after date opened.

**Plug or junk**: Wellbore, Type (tenant list; defaults Cement plug, Cast iron
bridge plug, Retrievable bridge plug, Cement retainer, Packer, Fish, Junk,
Fill, Sand, Other), Top, Bottom, Diameter, Blocks the wellbore (yes/no), Date
set, Date removed, Comments.

**Formation top**: Wellbore, Formation (a new name-only list), Top, Bottom
(optional), Comments. One row per formation per wellbore.

**Fluid level**: Completion, Date, Depth to fluid, Producing or static,
Stable (yes/no), Comments. One row per completion, date and kind.

### 5.3 Checks that warn

Shown on the well's page as a list, each naming the record it is about. None
of them stops a save.

- A string, cement job, perforation or plug reaches deeper than the wellbore's
  total depth.
- A casing component's outside diameter is larger than the hole section it
  sits in, or than the inside diameter of the casing string around it.
- A perforation open on today's date lies outside every casing or liner string
  and is not marked open hole.
- A main-pipe component has no outside diameter (it cannot be drawn to scale).

### 5.4 Deletion rules

- Deleting a wellbore or a completion deletes the records under it.
- A string type, component type, plug type, cement-top method or formation in
  use can be made inactive but not deleted.

## 6. Permissions

The stage 1B permissions cover this stage: Wells to see, Wells: edit to add
and change, Wells: delete to delete, Setup to manage the new lists.

## 7. Screens

The well page gains tabs. **Overview** is the stage 1B page.

- **Strings.** For each wellbore, its casing and liner strings; for each
  completion, its tubing and rod strings. Strings in the hole today are shown;
  a switch adds the pulled ones. Opening a string shows its components in
  order with each one's computed top and bottom. Components are added,
  edited, reordered and removed there. Actions: "Run a string" (optionally
  copying another string's components) and "Pull string" (sets the pulled
  date).
- **Hole and cement.** Hole sections and cement jobs with their stages.
- **Perforations.** Per completion, with open and closed shown apart.
- **Plugs and junk.** In the hole today first; removed ones on request.
- **Formations.**
- **Fluid levels.** Per completion, newest first.

The warnings from section 5.3 appear at the top of the well page with a count
on the tab they concern.

**Setup, Lists** gains string types, component types, plug types, cement-top
methods and formations.

## 8. Demo data

- The generator gives the same 300 wells downhole records: about 60% complete
  (hole, casing, cement, perforations, tubing, and rods where rod-pumped),
  20% partial, 20% none.
- Named cases on the lease "Mesa Verde Unit": a liner hung below surface; a
  well whose tubing was pulled and re-run three times; squeezed (closed)
  perforations with new ones above; a bridge plug with cement on top; a string
  with missing diameters; an ESP completion; a well that triggers each warning
  in section 5.3.
- A tenant that loaded demo data before this stage is offered "Add demo well
  detail", which adds these records to its demo wells and nothing else.
- Still deterministic, and still nothing taken from the research data.

## 9. Changes to the parent design

- Stage 2 becomes **2A Well detail** (this document) and **2B Schematic**.
- Directional surveys and a true well path move to a new later stage,
  "Surveys and trajectory". Until then the schematic is drawn straight, with
  a marker on horizontal wellbores.

## 10. Tests

- Each rule in section 5 has a test that breaks it and expects a refusal, and
  each warning in 5.3 has a test that triggers it and one that does not.
- Computed depths: a string hung at surface, a liner with a top depth, a
  zero-length component, and a reorder.
- "In the hole on a date" for strings, perforations and plugs, including the
  run date and the pulled date themselves.
- Tenant isolation for every new record, shared and dedicated.
- The generator's named cases are present and its output is repeatable.
- Screen tests for each tab, the string editor, and "pull and re-run".

## 11. Left to the builder

Table and column names, indexes, the layout of the tabs, the exact default
list entries, the generator's numbers, and the split of the work into tasks.

## 12. Calls made by the builder, for the owner to correct

- Length is required on every component (0 allowed). Diameters are optional.
- A liner is a string type of kind Liner that uses casing component types.
- Perforation status is not stored; "open" and "closed" follow from the dates.
  There is no separate "temporarily abandoned" perforation state.
- Depth and size problems are warnings, never refusals.
- Formations are a new name-only list alongside fields and routes.
