import { componentSymbols, stringKinds, type ComponentSymbol, type PlugSymbol } from '@/features/setup/api'
import { formatDate } from '../format'
import type { StringComponent, TubularString, WellDetail } from '../detail/api'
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
function segmentsOf(string: TubularString, fallback: number): Segment[] {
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
    return { string, component, top: component.top, bottom: component.bottom, od, id: recordedId ? component.insideDiameter! : od * 0.92, assumed }
  })
}

const covers = (x: { top: number; bottom: number }, depth: number) => x.top <= depth && depth <= x.bottom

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

  // --- Casing and liners: shallower strings are the outer ones. ---
  const casingStrings = bore.strings
    .filter((x) => x.isInHole)
    .sort((a, b) => (a.bottomDepth ?? a.topDepth) - (b.bottomDepth ?? b.topDepth) || a.topDepth - b.topDepth)
  const casing: Segment[] = casingStrings.flatMap((string, rank) =>
    segmentsOf(string, nominal.outerCasing * nominal.casingStep ** rank),
  )

  const completions = bore.completions
  const tubingStrings = completions.flatMap((c) => c.strings.filter((x) => x.isInHole && x.kind === stringKinds.tubing))
  const rodStrings = completions.flatMap((c) => c.strings.filter((x) => x.isInHole && x.kind === stringKinds.rods))
  const tubing = tubingStrings.map((string) => segmentsOf(string, nominal.tubing))
  const rods = rodStrings.map((string) => segmentsOf(string, nominal.rods))

  const diameters = [
    ...bore.holeSections.map((x) => x.diameter),
    ...casing.map((x) => x.od * 1.25),
    ...tubing.flat().map((x) => x.od),
    nominal.plug,
  ].filter((x) => Number.isFinite(x) && x > 0)
  const w = widthScale(Math.max(...diameters), maxHalfWidth)

  const holeAt = (depth: number) => {
    const section = bore.holeSections.find((x) => covers(x, depth))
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

  // --- Hole ---
  for (const section of bore.holeSections) {
    push({
      kind: 'hole',
      recordId: section.id,
      name: `Hole ${inches(section.diameter)}, ${interval(section.top, section.bottom)}`,
      tab: 'hole',
      top: section.top,
      bottom: section.bottom,
      inner: 0,
      outer: w(section.diameter),
      assumed: false,
      facts: [...fact('Diameter', inches(section.diameter)), ...fact('Interval', interval(section.top, section.bottom)), ...fact('Comments', section.comments)],
    })
  }

  // --- Cement: between its casing and the hole wall, or the next casing out. ---
  for (const job of bore.cementJobs) {
    const own = job.stringId ? casing.filter((x) => x.string.id === job.stringId) : []
    const cuts = new Set<number>([job.top, job.bottom])
    const within = (depth: number) => depth > job.top && depth < job.bottom
    bore.holeSections.forEach((x) => [x.top, x.bottom].filter(within).forEach((d) => cuts.add(d)))
    casing.forEach((x) => [x.top, x.bottom].filter(within).forEach((d) => cuts.add(d)))
    const depths = [...cuts].sort((a, b) => a - b)

    const pieces: { top: number; bottom: number; inner: number; outer: number; assumed: boolean }[] = []
    for (let i = 0; i + 1 < depths.length; i++) {
      const [top, bottom] = [depths[i], depths[i + 1]]
      const middle = (top + bottom) / 2
      const against = own.find((x) => covers(x, middle)) ?? (own.length === 0 ? casingAt(middle)[0] : undefined)
      const inner = against ? w(against.od) : 0
      const hole = holeAt(middle)
      const outside = casingAt(middle).filter((x) => w(x.id) > inner && x !== against)[0]
      let outer = hole ?? (outside ? w(outside.id) : null)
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
        recordId: job.id,
        name: `Cement, ${interval(job.top, job.bottom)}`,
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
  const drawString = (kind: 'casing' | 'tubing' | 'rods', string: TubularString, segments: Segment[], cx: number, fallback: number) => {
    const stringWarning = warnings.get(string.id) ?? null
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
      const own = [warnings.get(c.id), stringWarning].filter(Boolean).join(' ') || null
      push({
        kind: isPipe ? kind : 'component',
        recordId: c.id,
        name: isPipe
          ? `${string.stringType.name}, ${interval(segment.top, segment.bottom)}`
          : `${c.componentType.name} at ${feet(segment.top)} (${string.stringType.name})`,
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

  casingStrings.forEach((string, rank) =>
    drawString('casing', string, casing.filter((x) => x.string === string), centre, nominal.outerCasing * nominal.casingStep ** rank),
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

  return {
    width,
    height,
    centre,
    maxHalfWidth,
    window,
    ticks: axisTicks(window).map((depth) => ({ depth, y: y(depth) })),
    items,
    labels: [],
    assumed: [...new Set(items.filter((x) => x.assumed).map((x) => x.name))],
    empty: items.length === 0,
  }
}
