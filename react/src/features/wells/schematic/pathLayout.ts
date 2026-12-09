import type { ComponentSymbol, PlugSymbol } from '@/features/setup/api'
import type { PathPoint } from '../surveys/api'
import type { ItemKind, SchematicLayout } from './layout'
import type { DepthWindow } from './scale'

/** A place in the drawing, or in the section view in feet: across, then down. */
export type Spot = [number, number]

export interface PathSpot {
  /** Feet along the vertical section. */
  x: number
  /** Feet of true vertical depth. */
  y: number
  /** The way the hole runs in the section view, in degrees from straight down: 0 is down, 90 is level. */
  angle: number
  /** The surveyed inclination there, in degrees. */
  inclination: number
  /** True below the last survey station. */
  projected: boolean
}

const degrees = (radians: number) => (radians * 180) / Math.PI
const across = (point: PathPoint) => point.verticalSection ?? 0

/** The way the hole runs from one point to the next, or null when the two are in the same place. */
function heading(from: PathPoint, to: PathPoint): number | null {
  const [dx, dy] = [across(to) - across(from), to.tvd - from.tvd]
  return Math.abs(dx) < 1e-9 && Math.abs(dy) < 1e-9 ? null : degrees(Math.atan2(dx, dy))
}

/**
 * Where the hole is at a measured depth, going in a straight line between the points given.
 * A depth off either end gets the end. At a point where the hole turns, the angle is halfway
 * between the way in and the way out, so things drawn across it do not lean.
 */
export function pointAt(points: PathPoint[], measuredDepth: number): PathSpot {
  if (points.length === 0) {
    return { x: 0, y: measuredDepth, angle: 0, inclination: 0, projected: false }
  }

  const last = points.length - 1
  let index = points.findIndex((point) => point.measuredDepth >= measuredDepth)
  if (index === -1) {
    index = last
  }

  const here = points[index]
  const exact = index === 0 || here.measuredDepth <= measuredDepth
  if (exact) {
    const before = index > 0 ? heading(points[index - 1], here) : null
    const after = index < last ? heading(here, points[index + 1]) : null
    const angle = before !== null && after !== null ? (before + after) / 2 : (before ?? after ?? 0)
    return { x: across(here), y: here.tvd, angle, inclination: here.inclination, projected: here.isProjected }
  }

  const from = points[index - 1]
  const share = (measuredDepth - from.measuredDepth) / (here.measuredDepth - from.measuredDepth)
  return {
    x: across(from) + (across(here) - across(from)) * share,
    y: from.tvd + (here.tvd - from.tvd) * share,
    angle: heading(from, here) ?? 0,
    inclination: from.inclination + (here.inclination - from.inclination) * share,
    projected: here.isProjected,
  }
}

export interface PathBand {
  key: string
  part: number
  kind: ItemKind
  name: string
  muted: boolean
  assumed: boolean
  warning: string | null
  symbol?: ComponentSymbol | PlugSymbol
  /** Down the middle of the hole from the item's top to its bottom, as far as the window shows. */
  centre: Spot[]
  /** The outline of everything the item covers: what a click lands on and what selection is drawn around. */
  polygon: Spot[]
  /** Shapes to fill: two walls for casing, tubing and cement, one body for anything solid. */
  walls: Spot[][]
  /** Lines to stroke: the sides of the open hole, perforation ticks, a mark across the hole. */
  lines: Spot[][]
  /** The way the hole runs at the item's top, in degrees from straight down. */
  angle: number
  /** Half the item's width in the drawing. */
  halfWidth: number
  /** Where a component's or plug's symbol goes: its middle, the way the hole runs there, and its length along the hole. */
  glyph?: { x: number; y: number; angle: number; length: number }
}

export interface PathLayout {
  width: number
  height: number
  /** Drawing units to the foot, the same down and across. */
  scale: number
  /** Where zero vertical section and zero true vertical depth fall in the drawing. */
  origin: Spot
  /** What the straight view's widths are multiplied by here. */
  widthFactor: number
  window: DepthWindow
  /** The middle of the hole: the surveyed part, and the part below the last station. */
  line: { surveyed: Spot[]; projected: Spot[] }
  /** In painting order: outermost first. */
  bands: PathBand[]
  /** Measured depth along the hole. */
  depthTicks: { depth: number; x: number; y: number; angle: number }[]
  tvdTicks: { value: number; y: number }[]
  sectionTicks: { value: number; x: number }[]
  /** The frame the axes are drawn on. */
  frame: { left: number; top: number; right: number; bottom: number }
  /** The measured depth of the last station, when anything shown lies below it. */
  projectedFrom: number | null
}

/** Room kept for the true-vertical-depth figures on the left and the section figures underneath. */
const margin = { left: 62, top: 18, right: 22, bottom: 44 }

/** The widest half-width anything is drawn at; wider, and a curve's inside edge folds over itself. */
const widestHalf = 16

/** How far past the hole's sides a mark across it reaches. */
const overhang = 7

/** The least a drawing is tall, however flat the hole. */
const leastHeight = 260

/** A round step that gives a handful of ticks over a span. */
function step(span: number, about: number): number {
  const rough = Math.max(span, 1) / about
  const magnitude = 10 ** Math.floor(Math.log10(rough))
  const lead = rough / magnitude
  return (lead <= 1 ? 1 : lead <= 2 ? 2 : lead <= 5 ? 5 : 10) * magnitude
}

function multiples(from: number, to: number, of: number): number[] {
  const values: number[] = []
  for (let value = Math.ceil(from / of - 1e-9) * of; value <= to + 1e-9; value += of) {
    values.push(Math.round(value * 1000) / 1000 || 0)
  }
  return values
}

/**
 * Lays a straight schematic's items along the hole's path in the section view. Depth and distance
 * are to one scale, so a curve is its true shape; widths are not to that scale, as they are not in
 * the straight view either, and are kept narrow enough to bend. Nothing here decides what is
 * drawn: that is the straight layout's, and every item of it that the window shows is here.
 */
export function layoutAlongPath(layout: SchematicLayout, points: PathPoint[], options: { width: number; height: number }): PathLayout {
  const view = layout.window
  const widthFactor = Math.min(1, widestHalf / Math.max(layout.maxHalfWidth, ...layout.items.map((x) => x.outer), 1))

  // The depths the hole is drawn through: the window's ends and every path point between them.
  const inside = points.map((x) => x.measuredDepth).filter((depth) => depth > view.top && depth < view.bottom)
  const depths = [view.top, ...inside, view.bottom]
  const feet = depths.map((depth) => pointAt(points, depth))

  const pad = widestHalf + overhang
  const bounds = {
    left: Math.min(...feet.map((p) => p.x)),
    right: Math.max(...feet.map((p) => p.x)),
    top: Math.min(...feet.map((p) => p.y)),
    bottom: Math.max(...feet.map((p) => p.y)),
  }
  const room = {
    width: Math.max(options.width - margin.left - margin.right - 2 * pad, 1),
    height: Math.max(options.height - margin.top - margin.bottom - 2 * pad, 1),
  }
  const scale = Math.min(room.width / Math.max(bounds.right - bounds.left, 1), room.height / Math.max(bounds.bottom - bounds.top, 1))
  const height = Math.min(options.height, Math.max(leastHeight, (bounds.bottom - bounds.top) * scale + margin.top + margin.bottom + 2 * pad))
  const origin: Spot = [margin.left + pad - bounds.left * scale, margin.top + pad - bounds.top * scale]

  const place = (depth: number) => {
    const at = pointAt(points, depth)
    return { spot: [origin[0] + at.x * scale, origin[1] + at.y * scale] as Spot, angle: at.angle }
  }
  /** A spot beside the hole: `offset` to the right of the way it runs when positive (the low side in a lateral is negative). */
  const beside = (at: { spot: Spot; angle: number }, offset: number): Spot => {
    const turn = (at.angle * Math.PI) / 180
    return [at.spot[0] + offset * Math.cos(turn), at.spot[1] - offset * Math.sin(turn)]
  }

  const bands: PathBand[] = []
  for (const item of layout.items) {
    const top = Math.max(item.top, view.top)
    const bottom = Math.min(item.bottom, view.bottom)
    if (top > bottom) {
      continue
    }

    const outer = item.outer * widthFactor
    const inner = item.inner * widthFactor
    const along = [top, ...points.map((x) => x.measuredDepth).filter((depth) => depth > top && depth < bottom), ...(bottom > top ? [bottom] : [])]
    const places = along.map(place)
    const centre = places.map((x) => x.spot)
    const edge = (offset: number) => places.map((x) => beside(x, offset))
    const strip = (from: number, to: number) => [...edge(from), ...edge(to).reverse()]
    const band: PathBand = {
      key: item.key, part: item.part, kind: item.kind, name: item.name, muted: item.muted, assumed: item.assumed, warning: item.warning,
      symbol: item.symbol, centre, polygon: strip(-outer, outer), walls: [], lines: [], angle: places[0].angle, halfWidth: outer,
    }

    const acrossAt = (depth: number, from: number, to: number): [Spot, Spot] => {
      const at = place(depth)
      return [beside(at, from), beside(at, to)]
    }

    switch (item.kind) {
      case 'hole':
        band.lines = [edge(-outer), edge(outer)]
        break
      case 'cement':
        band.walls = [strip(-outer, -inner), strip(inner, outer)]
        break
      case 'casing':
      case 'tubing': {
        // A wall thinner than this would not show at all.
        const wall = Math.min(outer, Math.max(outer - inner, 1))
        band.walls = [strip(-outer, -outer + wall), strip(outer - wall, outer)]
        break
      }
      case 'rods':
      case 'component':
      case 'plug': {
        // Something a few feet long is a hair's width at this scale; it is given enough length to see and to click.
        const least = item.kind === 'rods' ? 0 : 5
        const length = Math.hypot(centre.at(-1)![0] - centre[0][0], centre.at(-1)![1] - centre[0][1])
        const middle = place((top + bottom) / 2)
        if (item.kind !== 'rods') {
          band.glyph = { x: middle.spot[0], y: middle.spot[1], angle: middle.angle, length: Math.max(length, least) }
        }
        if (length < least) {
          const turn = (middle.angle * Math.PI) / 180
          const reach = (sign: number): { spot: Spot; angle: number } => ({
            spot: [middle.spot[0] + (sign * Math.sin(turn) * least) / 2, middle.spot[1] + (sign * Math.cos(turn) * least) / 2],
            angle: middle.angle,
          })
          const ends = [reach(-1), reach(1)]
          band.polygon = [...ends.map((x) => beside(x, -outer)), ...ends.map((x) => beside(x, outer)).reverse()]
        }
        band.walls = [band.polygon]
        break
      }
      case 'perforation': {
        const length = (bottom - top) * scale
        const count = Math.max(1, Math.round(length / 5))
        const reach = Math.min(3, inner)
        band.lines = Array.from({ length: count }, (_, index) => top + ((index + 0.5) * (bottom - top)) / count).flatMap((depth) => [
          acrossAt(depth, -outer, -inner + reach),
          acrossAt(depth, inner - reach, outer),
        ])
        break
      }
      case 'formation':
      case 'fluid-level':
      case 'depth-mark':
        band.lines = [acrossAt(top, -outer - overhang, outer + overhang)]
        band.polygon = [...acrossAt(top - 2 / scale, -outer - overhang, outer + overhang), ...acrossAt(top + 2 / scale, -outer - overhang, outer + overhang).reverse()]
        break
    }

    bands.push(band)
  }

  const lastStation = Math.max(...points.filter((x) => !x.isProjected).map((x) => x.measuredDepth), Number.NEGATIVE_INFINITY)
  const anyProjected = points.some((x) => x.isProjected) && Number.isFinite(lastStation) && view.bottom > lastStation
  const split = anyProjected ? Math.max(lastStation, view.top) : view.bottom
  const line = {
    surveyed: depths.filter((depth) => depth < split).concat(split > view.top || !anyProjected ? [split] : []).map((depth) => place(depth).spot),
    projected: anyProjected ? [split, ...depths.filter((depth) => depth > split)].map((depth) => place(depth).spot) : [],
  }

  const frame = { left: margin.left, top: margin.top, right: options.width - margin.right, bottom: height - margin.bottom }
  const feetAt = { top: (frame.top - origin[1]) / scale, bottom: (frame.bottom - origin[1]) / scale, left: (frame.left - origin[0]) / scale, right: (frame.right - origin[0]) / scale }

  return {
    width: options.width,
    height,
    scale,
    origin,
    widthFactor,
    window: view,
    line,
    bands,
    depthTicks: multiples(Math.max(view.top, 1), view.bottom, 1000).map((depth) => {
      const at = place(depth)
      return { depth, x: at.spot[0], y: at.spot[1], angle: at.angle }
    }),
    tvdTicks: multiples(Math.max(feetAt.top, bounds.top - pad / scale), feetAt.bottom, step(feetAt.bottom - feetAt.top, 6)).map((value) => ({ value, y: origin[1] + value * scale })),
    sectionTicks: multiples(feetAt.left, feetAt.right, step(feetAt.right - feetAt.left, 7)).map((value) => ({ value, x: origin[0] + value * scale })),
    frame,
    projectedFrom: anyProjected ? lastStation : null,
  }
}
