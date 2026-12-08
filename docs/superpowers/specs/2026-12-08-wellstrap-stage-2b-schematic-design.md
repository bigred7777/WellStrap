# WellStrap Stage 2B: Wellbore schematic

**Status:** Draft for the owner's approval, 2026-12-08.
**Parent design:** `2026-12-07-wellstrap-design.md`. This document refines the
second half of its stage 2. Where the two disagree, this one wins.
**Builds on:** stage 2A (`2026-12-07-wellstrap-stage-2a-well-detail-design.md`).

## 1. Intent

After stage 2B every well page has a schematic: a drawing of one wellbore from
surface to total depth, made from the records entered in stage 2A, as the well
stands today or as it stood on any earlier date. Nobody draws anything. When a
string is pulled or a perforation is squeezed, the drawing changes because the
record changed.

The schematic is the reason an operator keeps downhole records in a system at
all. It has to be right, readable on a screen, and good enough on paper to take
to the rig.

## 2. Goals, non-goals, anti-goals

**Goals**

- A Schematic tab on the well page that draws the chosen wellbore to a true
  depth scale: hole, casing and liners, cement, tubing, rods, components,
  perforations, plugs and junk, formation tops, the latest fluid level, total
  depth and plug-back depth.
- The same drawing for any past date.
- A sidetrack shows the parent wellbore's casing above its kick-off point.
- A sensible drawing from partial records: a well with only casing draws its
  casing; a component with no diameter still appears.
- Clicking any item shows what it is and links to the tab where it is edited.
- A print layout and an SVG download.

**Non-goals**

- Deviated and horizontal well paths. The wellbore is drawn straight by
  measured depth (stage 6 adds surveys and the path).
- Wellhead, pumping unit and other surface equipment.
- Editing from the drawing.
- A generated PDF report with the operator's logo (later stage).

**Anti-goals**

- A drawing that hides a problem. Records that trigger a stage 2A warning are
  drawn as recorded and flagged, never silently corrected.
- A drawing that implies knowledge the records do not hold. Anything drawn
  with an assumed size is marked as assumed.
- Drawing code that can only be tested by looking at it.

## 3. What the study of the research data showed

- The earlier application reads all of a well's downhole rows in one call and
  draws on the client. Stage 2A's detail read already returns the same set,
  with depths computed and "in the hole" decided for a given date.
- Records are patchy: under half of wellbores have hole sizes, cement or
  casing, and accessories often have no diameter. The drawing must not depend
  on any one kind of record being present.
- Nothing from the research data is copied. Symbols and layout are our own.

## 4. Approaches considered

| Decision | Options | Chosen | Why |
|---|---|---|---|
| Where it is drawn | Server image; browser SVG | Browser SVG from a pure layout function | Interactive, prints sharply, one drawing stack, and the layout is testable as plain data. |
| Depth scale | Compressed; true linear | True linear by measured depth, with zoom to an interval | Real spacing matters at the rig; zoom handles a short interval in a deep well. |
| Widths | Fixed bands; to scale | Diameters to an exaggerated scale, nominal width when missing | Shows what fits inside what, and still draws incomplete records. |
| Placement | On Overview; own tab | Own tab, second after Overview | It needs the full page width and its own controls. |
| Past dates | Today only; date box | "As of" date box | The server already answers for any date. |
| Sidetracks | Alone; with parent casing | With parent casing above the kick-off point | A liner hanging in empty space misleads. |
| Symbols | Guess from names; attribute on the list entry | "Drawn as" on component types and plug types | Tenants rename and add entries; a name match would break. |
| Output | Screen only; print and SVG | Print layout and SVG download | Enough for the field now; no PDF engine to maintain. |

The owner chose these on 2026-12-08 ("go with your picks").

## 5. Data changes

Small, and all additive. One migration, `AddSchematic`.

### 5.1 "Drawn as" on list entries

`ComponentType.Symbol` and `PlugType.Symbol`, one value each from:

| Component symbols | Plug symbols |
|---|---|
| Pipe, Collar, Shoe, Hanger, Packer, Anchor, Nipple, Pump, EspPump, EspMotor, GasSeparator, SinkerBar, PolishedRod, Crossover, Generic | CementPlug, BridgePlug, Retainer, Packer, Fish, Fill, Generic |

- Default `Generic`. The upgrade command sets the symbol of each default entry
  that still has `Generic` and its default name (for example "Packer" to
  Packer, "Insert pump" to Pump, "Cast iron bridge plug" to BridgePlug).
- Setup, Lists gains a "Drawn as" column and field for these two lists.
- The detail read returns the symbol with each component and plug.

### 5.2 "Sidetracked from" on a wellbore

`Wellbore.ParentWellboreId` (optional, same well, not itself, no loops).

- With the existing `KickOffPoint` it says where the sidetrack leaves its
  parent. Both are edited in the wellbore dialog; the parent choice appears
  only when the well has another wellbore.
- Deleting a wellbore that others name as parent is refused
  (`WellStrap:Wellbores:HasSidetracks`).
- Demo data: the sidetrack on Mesa Verde Unit # 2H names the original hole.
  "Add demo well detail" and the upgrade command do not touch existing wells,
  so a tenant with demo wells already loaded sets it by hand or reloads.

### 5.3 The detail read

`WellboreDetailDto` gains `plugBackDepth`, `kickOffPoint`,
`parentWellboreId`, `kellyBushingHeight` and `depthReference`. No new
endpoint: the schematic uses `GET /api/app/well-detail/{id}?asOf=`.

## 6. The drawing

### 6.1 Layout function

`layoutSchematic(detail, wellboreId, options) -> SchematicLayout` is a pure
function in the React app. It returns shapes in drawing units (rectangles,
lines, symbols, labels), each tagged with the record it came from. The SVG
component only paints what it is given. All rules below live in the layout
function and are tested there.

### 6.2 What is drawn, outermost first

Half-sections mirrored about the centre line, like a conventional schematic.

1. **Depth axis** on the left: ticks at a round interval chosen for the range,
   labelled in feet, with the depth reference stated ("ft MD from KB").
2. **Formation tops:** dashed lines across the full width, named at the left.
3. **Hole:** the wall of each hole section at its diameter. Where no hole
   section covers a depth, no wall is drawn.
4. **Cement:** hatched fill between the cemented string's outside and the hole
   wall (or the next string out) from top of cement to bottom. A job not tied
   to a string fills against the innermost casing at that depth.
5. **Casing and liners:** each component as a wall segment at its outside
   diameter; shoes, collars and hangers as their symbols. The shoe depth is
   labelled.
6. **Perforations:** ticks through the casing wall on both sides over the
   interval. Open ones solid; closed ones grey and crossed. Open-hole
   intervals are bracketed instead of ticked.
7. **Plugs and junk:** drawn inside the innermost casing at that depth, by
   symbol. One that does not block the wellbore is drawn narrower.
8. **Tubing**, then **rods** inside it, each component by symbol. With more
   than one completion, each completion's tubing is drawn side by side.
9. **Fluid level:** the latest level on or before the date, a blue line and
   marker inside the casing, labelled with its date.
10. **Total depth and plug-back depth:** a line and label each.
11. **Labels** in a column on the right with leader lines: string name, size
    and weight, setting depth; component name and depth for non-pipe
    components. Labels are spread so they never overlap.

Only records in the hole (or open) on the chosen date are drawn. A check box
"Show closed perforations" (on by default) controls item 6's grey ticks.

### 6.3 Scale

- **Depth:** linear. The range is 0 to the deepest of total depth, hole
  bottom, string bottom, perforation and plug. A sidetrack's range starts at
  the top of what it draws (0 when the parent is shown).
- **Zoom:** "From" and "To" depth boxes and a Fit button. The mouse wheel over
  the drawing zooms about the pointer; dragging pans.
- **Width:** proportional to diameter, exaggerated so that the widest item
  uses the drawing's width. Rods and tubing keep a minimum visible width.

### 6.4 Missing and odd data

| Situation | What is drawn |
|---|---|
| Component with no outside diameter | The diameter of the nearest sized component in the same string; if none, a nominal width by string kind and rank. Drawn with a dashed outline; listed under "Assumed sizes". |
| String with no components | A dashed stub at its top depth, labelled "no components recorded". |
| No hole sections | No wall; cement fills to a nominal distance outside the casing. |
| No total depth | The range ends at the deepest record. |
| Nothing recorded at all | No drawing; a sentence saying so with links to the Strings and Hole tabs. |
| A record with a stage 2A warning | Drawn exactly as recorded, with a warning marker; the warning text appears in its details. |
| Casing wider than the hole or the casing outside it | Drawn at its recorded size, overlapping. Not clipped. |

### 6.5 Sidetracks

When the chosen wellbore names a parent and has a kick-off point:

- The parent's hole, casing and cement from surface down to the kick-off point
  are drawn in grey, without labels except the parent's name.
- A window marker is drawn at the kick-off point.
- The parent's tubing, rods, perforations and plugs are not drawn.
- Parents are followed up to the first wellbore (a sidetrack of a sidetrack).

Without a parent or kick-off point the wellbore is drawn alone, as recorded.

## 7. Screen

**Schematic tab** (second, after Overview), address
`/wells/{id}/schematic?wellbore=&asOf=&from=&to=`, so a view can be linked.

- Controls above the drawing: wellbore selector (hidden with one wellbore),
  "As of" date (today by default, not after today), From and To depth, Fit,
  "Show closed perforations", Print, Download SVG.
- The drawing fills the width; a details panel sits beside it on wide screens
  and below it on narrow ones.
- Clicking or pressing Enter on an item selects it. The panel shows its kind,
  name, depths, sizes, dates, comments, any warning, and "Open on the Strings
  tab" (or the tab it belongs to).
- Every drawn item is reachable by keyboard and has a text name ("Production
  casing, 0 to 8,400 ft"). A table of the same items, in depth order, is
  available under "Show as a list" for screen readers and for checking.
- The stage 2A warnings box stays above the tabs; its Schematic-relevant
  items also carry markers on the drawing.
- When "As of" is not today, a banner says "Showing the well as of {date}".

**Print** uses a print stylesheet: well name, API number, operator, wellbore,
date shown, date printed, the drawing at full page height, then the list of
strings and perforations. No navigation or buttons.

**Download SVG** saves the drawing with its labels as a standalone file named
`{lease} {well number} schematic {date}.svg`.

Viewing needs `WellStrap.Wells`. Nothing on this tab changes data.

## 8. Tests

- **Layout function (most of the tests):** each rule in 6.2 to 6.5 from small
  hand-built wells: depth mapping, width mapping, cement between the right
  surfaces, perforation ticks at the right depths, plugs inside the innermost
  casing, labels that do not overlap, every row of the table in 6.4, sidetrack
  with and without a parent, a past date dropping a pulled string, two
  completions side by side.
- **Component:** the controls change the address and the drawing; selecting an
  item fills the panel and its link goes to the right tab; keyboard reach;
  the list view matches the drawing; empty state.
- **Server:** symbols saved, defaulted and returned; parent wellbore rules and
  the delete refusal; the new fields on the detail read; tenant isolation of
  the new columns; routes pinned.
- **Demo data:** the demo wells' default list entries carry symbols; 2H's
  sidetrack names its parent after a fresh load.
- **By eye:** the first-run guide gains step 11, which opens named demo wells
  (9 liner, 10 plugged, 11 with a past date, 12 squeezed perforations, 2H
  sidetrack, 16 warning) and says what each should look like.

## 9. Changes to the parent design

None to the stage list. Stage 6 will replace the straight centre line with the
surveyed path; the layout function's depth mapping is the one place that
changes.

## 10. Left to the builder

- The exact look of each symbol, colours, hatch patterns and fonts, within the
  app's existing style.
- The tick-interval and label-spreading algorithms.
- How the SVG file embeds its styles.

## 11. Calls made by the builder, for the owner to correct

- Depths are measured depths from the wellbore's depth reference, as entered.
  The kelly-bushing height is shown in the header but not added or subtracted.
- Formation names sit on the left and equipment labels on the right.
- Closed perforations are shown by default; pulled strings and removed plugs
  are never shown for the chosen date.
- A tenant that already loaded demo wells does not get 2H's parent set
  automatically.
