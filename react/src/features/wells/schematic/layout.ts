import { componentSymbols, stringKinds, type ComponentSymbol, type PlugSymbol } from '@/features/setup/api'
import { formatDate } from '../format'
import type { StringComponent, TubularString, WellboreDetail, WellDetail } from '../detail/api'
import { feet, interval, num } from '../detail/format'
import { axisTicks, depthRange, depthScale, resolveWindow, widthScale, type DepthWindow } from './scale'

/*
 * Turns a well's downhole records into shapes. Nothing here touches the page: the result is plain
 * data in drawing units, so every drawing rule can be checked without looking at a picture.
 *
 * Depths are measured depths in feet exactly as recorded. Widths are half-widths from the centre
 * line, in proportion to diameter. Records are never corrected: casing recorded wider than the
 * hole is drawn wider than the hole.
 */

export type ItemKind =
  | 'hole'
  | 'cement'
  | 'casing'
  | 'tubing'
  | 'rods'
  | 'component'
  | 'perforation'
  | 'plug'
  | 'formation'
  | 'fluid-level'
  | 'depth-mark'

/** The tab of the well page a drawn record is edited on. */
export type DetailTab = 'overview' | 'strings' | 'hole' | 'perforations' | 'plugs' | 'formations' | 'fluid-levels'

export interface SchematicItem {
  /** `${kind}:${recordId}`. A record drawn in several pieces (cement) shares its key across them. */
  key: string
  /** Which piece of the record this is, from 0. */
  part: number
  kind: ItemKind
  recordId: string
  /** What a screen reader and the list view call it: "Production casing, 0 to 8,400 ft". */
  name: string
  tab: DetailTab
  /** Depths in feet, as recorded. Never clipped. */
  top: number
  bottom: number
  /** Distance down the drawing, clipped to what is shown. */
  y1: number
  y2: number
  /** The x of this item's own centre line; tubing of a second completion sits beside the first. */
  cx: number
  /** Half-widths from `cx`. `inner` is 0 for anything solid. */
  inner: number
  outer: number
  symbol?: ComponentSymbol | PlugSymbol
  /** True when its size was not recorded and a stand-in was used. */
  assumed: boolean
  /** True for closed perforations and for a sidetrack's parent wellbore. */
  muted: boolean
  warning: string | null
  /** What the details panel shows, in order. */
  facts: { label: string; value: string }[]
}

export interface SchematicLabel {
  itemKey: string
  side: 'left' | 'right'
  text: string
  /** Where the labelled thing is. */
  anchorY: number
  /** Where the text is drawn, after spreading. */
  y: number
}

export interface SchematicLayout {
  width: number
  height: number
  /** The x of the wellbore's centre line. */
  centre: number
  /** The half-width given to the widest thing drawn. */
  maxHalfWidth: number
  window: DepthWindow
  ticks: { depth: number; y: number }[]
  /** In painting order: outermost first. */
  items: SchematicItem[]
  labels: SchematicLabel[]
  /** Names of the items drawn with a stand-in size. */
  assumed: string[]
  /** True when there is nothing to draw. */
  empty: boolean
}

export interface LayoutOptions {
  width: number
  height: number
  from?: number
  to?: number
  showClosedPerforations: boolean
}

/** Space kept clear above and below the depth range. */
export const verticalPadding = 24

/** Stand-in outside diameters, in inches, for strings with no size recorded anywhere. */
export const nominal = { outerCasing: 9.625, casingStep: 0.7, tubing: 2.875, rods: 0.875, plug: 5.5 } as const

/** How tall, in drawing units, something with no thickness of its own is drawn. */
const thin = 6

type Fact = { label: string; value: string }
const fact = (label: string, value: string | null | undefined): Fact[] => (value ? [{ label, value }] : [])
const inches = (value: number | null | undefined) => (value === null || value === undefined ? null : `${num(value)} in`)

interface Segment {
  /** True when it belongs to the wellbore this one was sidetracked from. */
  muted: boolean
  string: TubularString
  component: StringComponent
  top: number
  bottom: number
  /** Outside and inside diameters in inches, recorded or stood in for. */
  od: number
  id: number
  assumed: boolean
}

/** Every component of a string with a diameter to draw it at. */
function segmentsOf(string: TubularString, fallback: number, muted = false): Segment[] {
  const sized = string.components.filter((x) => x.outsideDiameter !== null && x.outsideDiameter > 0)
  return string.components.map((component) => {
    let od = component.outsideDiameter !== null && component.outsideDiameter > 0 ? component.outsideDiameter : null
    const assumed = od === null
    if (od === null && sized.length > 0) {
      // The nearest component of the same string that has a size.
      const nearest = sized.reduce((best, x) =>
        Math.abs(x.sequence - component.sequence) < Math.abs(best.sequence - component.sequence) ? x : best,
      )
      od = nearest.outsideDiameter
    }
    od ??= fallback
    const recordedId = component.insideDiameter !== null && component.insideDiameter > 0 && component.insideDiameter < od
    return { muted, string, component, top: component.top, bottom: component.bottom, od, id: recordedId ? component.insideDiameter! : od * 0.92, assumed }
  })
}

const covers = (x: { top: number; bottom: number }, depth: number) => x.top <= depth && depth <= x.bottom

/** The least distance, in drawing units, between two labels on the same side. */
export const labelHeight = 14

/**
 * Moves labels apart so none sits on another, without changing their order. Each is pushed down
 * just far enough to clear the one above; if that runs the last one off the bottom, the run is
 * pulled back up from the end.
 */
function spread(labels: SchematicLabel[], limit: number) {
  labels.sort((a, b) => a.anchorY - b.anchorY)
  labels.forEach((label, index) => {
    label.y = index === 0 ? label.anchorY : Math.max(label.anchorY, labels[index - 1].y + labelHeight)
  })
  for (let index = labels.length - 1, ceiling = limit; index >= 0; index--, ceiling -= labelHeight) {
    labels[index].y = Math.min(labels[index].y, ceiling)
  }
}

/** A diameter as it is said in the field: 5 1/2, 8 5/8, 2 7/8. Anything not on a sixteenth stays a decimal. */
export function inchText(diameter: number): string {
  const sixteenths = diameter * 16
  if (Math.abs(sixteenths - Math.round(sixteenths)) > 1e-6) {
    return num(diameter)
  }
  const whole = Math.floor(diameter + 1e-9)
  let [top, bottom] = [Math.round(sixteenths) - whole * 16, 16]
  while (top > 0 && top % 2 === 0) {
    top /= 2
    bottom /= 2
  }
  return top === 0 ? String(whole) : whole === 0 ? `${top}/${bottom}` : `${whole} ${top}/${bottom}`
}

export function layoutSchematic(detail: WellDetail, wellboreId: string, options: LayoutOptions): SchematicLayout {
  const { width, height } = options
  const centre = Math.round(width * 0.43)
  const maxHalfWidth = Math.round(width * 0.19)
  const blank: SchematicLayout = {
    width, height, centre, maxHalfWidth, window: { top: 0, bottom: 0 }, ticks: [], items: [], labels: [], assumed: [], empty: true,
  }

  const bore = detail.wellbores.find((x) => x.id === wellboreId)
  const range = depthRange(detail, wellboreId)
  if (!bore || !range) {
    return blank
  }

  const window = resolveWindow(range, options.from, options.to)
  const scale = depthScale(window, height - 2 * verticalPadding)
  const y = (depth: number) => verticalPadding + scale(depth)
  const clampY = (value: number) => Math.min(height - verticalPadding, Math.max(verticalPadding, value))

  const warnings = new Map<string, string>()
  for (const warning of detail.warnings) {
    warnings.set(warning.recordId, [warnings.get(warning.recordId), warning.message].filter(Boolean).join(' '))
  }

  // --- The wellbores this one was sidetracked from, nearest first, each shown above where it was left. ---
  const ancestors: { bore: WellboreDetail; limit: number }[] = []
  const seen = new Set([bore.id])
  for (let child = bore, limit = Infinity; child.parentWellboreId !== null && child.kickOffPoint !== null; ) {
    const parent = detail.wellbores.find((x) => x.id === child.parentWellboreId)
    // A parent that is missing, or one already followed, ends the chain.
    if (!parent || seen.has(parent.id)) {
      break
    }
    seen.add(parent.id)
    limit = Math.min(limit, child.kickOffPoint)
    ancestors.push({ bore: parent, limit })
    child = parent
  }

  // --- Casing and liners: shallower strings are the outer ones. ---
  const inHole = (source: WellboreDetail) =>
    source.strings
      .filter((x) => x.isInHole)
      .sort((a, b) => (a.bottomDepth ?? a.topDepth) - (b.bottomDepth ?? b.topDepth) || a.topDepth - b.topDepth)
  const rankWidth = (rank: number) => nominal.outerCasing * nominal.casingStep ** rank
  const casingStrings = inHole(bore)
  const parentStrings = ancestors.flatMap(({ bore: parent, limit }) =>
    inHole(parent)
      .map((string, rank) => ({ string, rank, limit }))
      .filter((x) => x.string.topDepth < x.limit),
  )
  const casing: Segment[] = [
    ...casingStrings.flatMap((string, rank) => segmentsOf(string, rankWidth(rank))),
    // Cut off at the kick-off point: below it the parent is another hole.
    ...parentStrings.flatMap(({ string, rank, limit }) =>
      segmentsOf(string, rankWidth(rank), true)
        .filter((x) => x.top < limit)
        .map((x) => ({ ...x, bottom: Math.min(x.bottom, limit) })),
    ),
  ]
  const holes = [
    ...bore.holeSections.map((x) => ({ ...x, muted: false })),
    ...ancestors.flatMap(({ bore: parent, limit }) =>
      parent.holeSections.filter((x) => x.top < limit).map((x) => ({ ...x, bottom: Math.min(x.bottom, limit), muted: true })),
    ),
  ]
  const cementJobs = [
    ...bore.cementJobs.map((x) => ({ ...x, muted: false })),
    ...ancestors.flatMap(({ bore: parent, limit }) =>
      parent.cementJobs.filter((x) => x.top < limit).map((x) => ({ ...x, bottom: Math.min(x.bottom, limit), muted: true })),
    ),
  ]
  /** A parent's records are told apart from this wellbore's own by their key and their name. */
  const parentId = (id: string, muted: boolean) => (muted ? `parent:${id}` : id)
  const parentName = (name: string, muted: boolean) => (muted ? `${name} (parent wellbore)` : name)

  const completions = bore.completions
  const tubingStrings = completions.flatMap((c) => c.strings.filter((x) => x.isInHole && x.kind === stringKinds.tubing))
  const rodStrings = completions.flatMap((c) => c.strings.filter((x) => x.isInHole && x.kind === stringKinds.rods))
  const tubing = tubingStrings.map((string) => segmentsOf(string, nominal.tubing))
  const rods = rodStrings.map((string) => segmentsOf(string, nominal.rods))

  const diameters = [
    ...holes.map((x) => x.diameter),
    ...casing.map((x) => x.od * 1.25),
    ...tubing.flat().map((x) => x.od),
    nominal.plug,
  ].filter((x) => Number.isFinite(x) && x > 0)
  const w = widthScale(Math.max(...diameters), maxHalfWidth)

  const holeAt = (depth: number) => {
    const section = holes.find((x) => covers(x, depth))
    return section ? w(section.diameter) : null
  }
  /** The casing components across a depth, innermost first. */
  const casingAt = (depth: number) => casing.filter((x) => covers(x, depth)).sort((a, b) => a.od - b.od)
  /** How far out the open bore reaches at a depth: inside the innermost casing, else the hole wall. */
  const boreAt = (depth: number): { half: number; assumed: boolean } => {
    const innermost = casingAt(depth)[0]
    if (innermost) {
      return { half: w(innermost.id), assumed: innermost.assumed }
    }
    const hole = holeAt(depth)
    return hole !== null ? { half: hole, assumed: false } : { half: w(nominal.plug), assumed: true }
  }

  const items: SchematicItem[] = []
  const push = (item: Omit<SchematicItem, 'key' | 'part' | 'y1' | 'y2' | 'cx' | 'muted' | 'warning'> & Partial<SchematicItem>) => {
    // Wholly outside what is shown: left out. Partly inside: drawn to the edge.
    if (item.bottom < window.top || item.top > window.bottom) {
      return
    }
    const [rawTop, rawBottom] = [y(item.top), y(item.bottom)]
    const y1 = clampY(rawTop)
    // A plug with no bottom, a fluid level or a depth mark has no height of its own; give it a little.
    const y2 = rawBottom - rawTop < thin ? y1 + thin : clampY(rawBottom)
    const key = `${item.kind}:${item.recordId}`
    items.push({
      cx: centre,
      muted: false,
      warning: warnings.get(item.recordId) ?? null,
      ...item,
      key,
      part: items.filter((x) => x.key === key).length,
      y1,
      y2,
    })
  }

  // --- Formation tops: lines across the whole drawing, behind everything. ---
  for (const top of bore.formationTops) {
    push({
      kind: 'formation',
      recordId: top.id,
      name: `${top.formation.name} top at ${feet(top.top)}`,
      tab: 'formations',
      top: top.top,
      bottom: top.top,
      inner: 0,
      outer: maxHalfWidth,
      assumed: false,
      facts: [...fact('Formation', top.formation.name), ...fact('Top', feet(top.top)), ...fact('Bottom', top.bottom !== null ? feet(top.bottom) : null), ...fact('Comments', top.comments)],
    })
  }

  // --- Hole ---
  for (const section of holes) {
    push({
      kind: 'hole',
      recordId: parentId(section.id, section.muted),
      muted: section.muted,
      name: parentName(`Hole ${inches(section.diameter)}, ${interval(section.top, section.bottom)}`, section.muted),
      tab: 'hole',
      top: section.top,
      bottom: section.bottom,
      inner: 0,
      outer: w(section.diameter),
      assumed: false,
      facts: [...fact('Diameter', inches(section.diameter)), ...fact('Interval', interval(section.top, section.bottom)), ...fact('Comments', section.comments)],
    })
  }

  // --- Cement: between its casing and the next casing out, or the hole wall. ---
  for (const job of cementJobs) {
    const own = job.stringId ? casing.filter((x) => x.string.id === job.stringId) : []
    const cuts = new Set<number>([job.top, job.bottom])
    const within = (depth: number) => depth > job.top && depth < job.bottom
    holes.forEach((x) => [x.top, x.bottom].filter(within).forEach((d) => cuts.add(d)))
    casing.forEach((x) => [x.top, x.bottom].filter(within).forEach((d) => cuts.add(d)))
    const depths = [...cuts].sort((a, b) => a - b)

    const pieces: { top: number; bottom: number; inner: number; outer: number; assumed: boolean }[] = []
    for (let i = 0; i + 1 < depths.length; i++) {
      const [top, bottom] = [depths[i], depths[i + 1]]
      const middle = (top + bottom) / 2
      const against = own.find((x) => covers(x, middle)) ?? (own.length === 0 ? casingAt(middle)[0] : undefined)
      const inner = against ? w(against.od) : 0
      // The annulus ends at the next casing out where there is one, and at the hole wall where there is not.
      const outside = casingAt(middle).filter((x) => w(x.id) > inner && x !== against)[0]
      let outer = outside ? w(outside.id) : holeAt(middle)
      const assumed = outer === null
      outer ??= inner > 0 ? inner * 1.25 : w(nominal.outerCasing)
      // Casing recorded wider than the hole leaves no room; a sliver keeps the cement visible.
      outer = Math.max(outer, inner + 2)
      const last = pieces.at(-1)
      if (last && last.bottom === top && last.inner === inner && last.outer === outer) {
        last.bottom = bottom
      } else {
        pieces.push({ top, bottom, inner, outer, assumed })
      }
    }

    const stages = job.stages.map((s) => [s.kind === 1 ? 'Lead' : 'Tail', s.sacks !== null ? `${num(s.sacks)} sacks` : null, s.cementClass ? `class ${s.cementClass}` : null].filter(Boolean).join(' '))
    for (const piece of pieces) {
      push({
        kind: 'cement',
        recordId: parentId(job.id, job.muted),
        muted: job.muted,
        name: parentName(`Cement, ${interval(job.top, job.bottom)}`, job.muted),
        tab: 'hole',
        ...piece,
        facts: [
          ...fact('Interval', interval(job.top, job.bottom)),
          ...fact('String cemented', job.string?.name),
          ...fact('Top found by', job.topMethod?.name),
          ...fact('Job date', job.jobDate ? formatDate(job.jobDate) : null),
          ...fact('Stages', stages.join('; ')),
          ...fact('Comments', job.comments),
        ],
      })
    }
  }

  // --- Strings ---
  const stringFacts = (s: TubularString): Fact[] => [
    ...fact('String', s.stringType.name),
    ...fact('Run', formatDate(s.runDate)),
    ...fact('Set at', s.bottomDepth !== null ? feet(s.bottomDepth) : null),
  ]
  const drawString = (
    kind: 'casing' | 'tubing' | 'rods',
    string: TubularString,
    segments: Segment[],
    cx: number,
    fallback: number,
    muted = false,
  ) => {
    const stringWarning = muted ? null : (warnings.get(string.id) ?? null)
    if (segments.length === 0 && muted) {
      return
    }
    if (segments.length === 0) {
      push({
        kind,
        recordId: string.id,
        name: `${string.stringType.name}, no components recorded, top at ${feet(string.topDepth)}`,
        tab: 'strings',
        top: string.topDepth,
        bottom: string.topDepth,
        cx,
        inner: kind === 'rods' ? 0 : w(fallback) * 0.92,
        outer: w(fallback),
        assumed: true,
        warning: stringWarning,
        facts: [...stringFacts(string), { label: 'Components', value: 'None recorded' }, ...fact('Comments', string.comments)],
      })
      return
    }

    for (const segment of segments) {
      const c = segment.component
      const isPipe = c.symbol === componentSymbols.pipe || c.isMainPipe
      const own = muted ? null : [warnings.get(c.id), stringWarning].filter(Boolean).join(' ') || null
      push({
        kind: isPipe ? kind : 'component',
        recordId: parentId(c.id, muted),
        muted,
        name: parentName(
          isPipe
            ? `${string.stringType.name}, ${interval(segment.top, segment.bottom)}`
            : `${c.componentType.name} at ${feet(segment.top)} (${string.stringType.name})`,
          muted,
        ),
        tab: 'strings',
        top: segment.top,
        bottom: segment.bottom,
        cx,
        inner: kind === 'rods' || !isPipe ? 0 : w(segment.id),
        outer: w(segment.od),
        symbol: c.symbol,
        assumed: segment.assumed,
        warning: own,
        facts: [
          ...fact('Component', c.componentType.name),
          ...stringFacts(string),
          ...fact('Interval', interval(segment.top, segment.bottom)),
          ...fact('Quantity', String(c.quantity)),
          ...fact('Length', feet(c.length)),
          ...fact('Outside diameter', inches(c.outsideDiameter) ?? `Not recorded; drawn as ${inches(segment.od)}`),
          ...fact('Inside diameter', inches(c.insideDiameter)),
          ...fact('Weight', c.weight !== null ? `${num(c.weight)} lb/ft` : null),
          ...fact('Grade', c.grade),
          ...fact('Make and model', [c.manufacturer, c.model].filter(Boolean).join(' ')),
          ...fact('Comments', c.comments),
        ],
      })
    }
  }

  parentStrings.forEach(({ string, rank }) =>
    drawString('casing', string, casing.filter((x) => x.string === string), centre, rankWidth(rank), true),
  )
  casingStrings.forEach((string, rank) =>
    drawString('casing', string, casing.filter((x) => x.string === string), centre, rankWidth(rank)),
  )

  // --- Perforations: on the innermost casing; open-hole intervals on the hole wall. ---
  for (const completion of completions) {
    for (const perforation of completion.perforations) {
      if (!perforation.isOpen && !options.showClosedPerforations) {
        continue
      }
      const middle = (perforation.top + perforation.bottom) / 2
      const pipe = perforation.isOpenHole ? undefined : casingAt(middle)[0]
      const hole = holeAt(middle)
      const half = pipe ? w(pipe.od) : (hole ?? w(nominal.plug))
      push({
        kind: 'perforation',
        recordId: perforation.id,
        name: `${perforation.isOpen ? 'Open' : 'Closed'} ${perforation.isOpenHole ? 'open-hole interval' : 'perforations'}, ${interval(perforation.top, perforation.bottom)}`,
        tab: 'perforations',
        top: perforation.top,
        bottom: perforation.bottom,
        inner: half,
        outer: half + 10,
        assumed: pipe ? pipe.assumed : hole === null,
        muted: !perforation.isOpen,
        facts: [
          ...fact('Interval', interval(perforation.top, perforation.bottom)),
          ...fact('Name', perforation.name),
          { label: 'State', value: perforation.isOpen ? 'Open' : 'Closed' },
          ...fact('Opened', perforation.openedDate ? formatDate(perforation.openedDate) : null),
          ...fact('Closed', perforation.closedDate ? formatDate(perforation.closedDate) : null),
          ...fact('Kind', perforation.isOpenHole ? 'Open hole' : null),
          ...fact('Shots per foot', perforation.shotsPerFoot !== null ? num(perforation.shotsPerFoot) : null),
          ...fact('Comments', perforation.comments),
        ],
      })
    }
  }

  // --- Plugs and junk: inside the innermost casing at that depth. ---
  for (const plug of bore.plugs.filter((x) => x.isInHole)) {
    const at = boreAt(plug.top)
    push({
      kind: 'plug',
      recordId: plug.id,
      name: `${plug.plugType.name} at ${interval(plug.top, plug.bottom)}`,
      tab: 'plugs',
      top: plug.top,
      bottom: plug.bottom ?? plug.top,
      inner: 0,
      outer: plug.blocksWellbore ? at.half : at.half * 0.5,
      symbol: plug.symbol,
      assumed: at.assumed,
      facts: [
        ...fact('What', plug.plugType.name),
        ...fact('Depth', interval(plug.top, plug.bottom)),
        ...fact('Diameter', inches(plug.diameter)),
        { label: 'Blocks the wellbore', value: plug.blocksWellbore ? 'Yes' : 'No' },
        ...fact('Set', plug.setDate ? formatDate(plug.setDate) : null),
        ...fact('Comments', plug.comments),
      ],
    })
  }

  // --- Tubing, side by side when there is more than one string, then the rods inside each. ---
  const slotWidth = Math.max(...tubing.flat().map((x) => w(x.od)), w(nominal.tubing)) * 2 + 6
  const slot = (index: number, count: number) => centre + (index - (count - 1) / 2) * slotWidth
  const slotOf = new Map<string, number>()
  tubingStrings.forEach((string, index) => {
    const cx = slot(index, tubingStrings.length)
    slotOf.set(string.completionId ?? string.id, cx)
    drawString('tubing', string, tubing[index], cx, nominal.tubing)
  })
  rodStrings.forEach((string, index) => {
    const cx = slotOf.get(string.completionId ?? '') ?? slot(index, Math.max(rodStrings.length, 1))
    drawString('rods', string, rods[index], cx, nominal.rods)
  })

  // --- The latest fluid level on or before the date shown. ---
  const level = completions
    .flatMap((x) => x.fluidLevels)
    .filter((x) => x.date <= detail.asOf)
    .sort((a, b) => b.date.localeCompare(a.date))[0]
  if (level) {
    const at = boreAt(level.depth)
    push({
      kind: 'fluid-level',
      recordId: level.id,
      name: `Fluid level at ${feet(level.depth)} on ${formatDate(level.date)}`,
      tab: 'fluid-levels',
      top: level.depth,
      bottom: level.depth,
      inner: 0,
      outer: at.half,
      assumed: at.assumed,
      facts: [
        ...fact('Depth to fluid', feet(level.depth)),
        ...fact('Date', formatDate(level.date)),
        { label: 'Kind', value: level.kind === 1 ? 'Producing' : 'Static' },
        { label: 'Stable', value: level.isStable ? 'Yes' : 'No' },
        ...fact('Comments', level.comments),
      ],
    })
  }

  // --- Total depth and plug-back depth ---
  const mark = (id: string, label: string, depth: number | null) => {
    if (depth !== null) {
      push({
        kind: 'depth-mark',
        recordId: `${id}:${bore.id}`,
        name: `${label} ${feet(depth)}`,
        tab: 'overview',
        top: depth,
        bottom: depth,
        inner: 0,
        outer: maxHalfWidth,
        assumed: false,
        facts: [{ label, value: feet(depth) }],
      })
    }
  }
  mark('pbtd', 'Plug-back depth', bore.plugBackDepth)
  mark('td', 'Total depth', bore.totalDepth)
  if (ancestors.length > 0) {
    mark('window', 'Sidetrack window', bore.kickOffPoint)
  }

  // --- Labels ---
  const labels: SchematicLabel[] = []
  const visible = (depth: number) => depth >= window.top && depth <= window.bottom
  const label = (item: SchematicItem | undefined, side: 'left' | 'right', text: string, depth: number) => {
    if (item && visible(depth) && !labels.some((x) => x.itemKey === item.key)) {
      labels.push({ itemKey: item.key, side, text, anchorY: y(depth), y: y(depth) })
    }
  }
  const itemOf = (recordId: string) => items.find((x) => x.recordId === recordId)

  for (const string of [...casingStrings, ...tubingStrings, ...rodStrings]) {
    const last = string.components.at(-1)
    const pipe = string.components.find((x) => x.isMainPipe && x.outsideDiameter !== null) ?? string.components.find((x) => x.outsideDiameter !== null)
    const size = [pipe?.outsideDiameter ? `${inchText(pipe.outsideDiameter)} in` : null, pipe?.weight ? `${num(pipe.weight)} lb/ft` : null].filter(Boolean)
    if (last) {
      // Named at its shoe: that depth is what a string is known by.
      label(itemOf(last.id), 'right', [string.stringType.name, ...size, `at ${feet(last.bottom)}`].join(' '), last.bottom)
    } else {
      label(itemOf(string.id), 'right', `${string.stringType.name}, no components recorded`, string.topDepth)
    }
    for (const c of string.components.filter((x) => x !== last && !(x.symbol === componentSymbols.pipe || x.isMainPipe))) {
      label(itemOf(c.id), 'right', `${c.componentType.name} ${feet(c.top)}`, c.top)
    }
  }
  for (const item of items) {
    if (item.muted && item.kind !== 'perforation') {
      continue
    }
    if (item.kind === 'plug') {
      label(item, 'right', item.name.replace(' at ', ' '), item.top)
    } else if (item.kind === 'perforation') {
      label(item, 'right', `${item.name.includes('open-hole') ? 'Open hole' : 'Perforations'} ${interval(item.top, item.bottom)}${item.muted ? ' (closed)' : ''}`, item.top)
    } else if (item.kind === 'fluid-level') {
      label(item, 'right', item.name.replace(' at ', ' ').replace(' on ', ', '), item.top)
    } else if (item.kind === 'depth-mark') {
      const parent = item.recordId.startsWith('window:') ? ancestors[0]?.bore : undefined
      label(item, 'right', parent ? `${item.name}, from ${parent.name ?? `wellbore ${parent.number}`}` : item.name, item.top)
    } else if (item.kind === 'formation') {
      label(item, 'left', item.name.replace(' top at ', ' '), item.top)
    }
  }
  spread(labels.filter((x) => x.side === 'right'), height - verticalPadding)
  spread(labels.filter((x) => x.side === 'left'), height - verticalPadding)
  // Left side first, then down the page: the order they are read in.
  labels.sort((a, b) => a.side.localeCompare(b.side) || a.y - b.y)

  return {
    width,
    height,
    centre,
    maxHalfWidth,
    window,
    ticks: axisTicks(window).map((depth) => ({ depth, y: y(depth) })),
    items,
    labels,
    assumed: [...new Set(items.filter((x) => x.assumed).map((x) => x.name))],
    empty: items.length === 0,
  }
}
