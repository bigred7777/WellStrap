import type { WellDetail } from '../detail/api'

/** A span of measured depth, in feet. */
export interface DepthWindow {
  top: number
  bottom: number
}

/**
 * The depths a wellbore's drawing has to cover: from surface to the deepest thing recorded.
 * A sidetrack with a kick-off point but no parent to draw above it starts at its own shallowest
 * record instead, so the page is not mostly empty. Null when nothing recorded has a depth.
 */
export function depthRange(detail: WellDetail, wellboreId: string): DepthWindow | null {
  const bore = detail.wellbores.find((x) => x.id === wellboreId)
  if (!bore) {
    return null
  }

  const tops: number[] = []
  const bottoms: number[] = []
  const add = (top: number | null | undefined, bottom?: number | null) => {
    if (typeof top === 'number' && Number.isFinite(top)) {
      tops.push(top)
      bottoms.push(top)
    }
    if (typeof bottom === 'number' && Number.isFinite(bottom)) {
      bottoms.push(bottom)
    }
  }

  add(bore.totalDepth)
  add(bore.plugBackDepth)
  bore.holeSections.forEach((x) => add(x.top, x.bottom))
  bore.cementJobs.forEach((x) => add(x.top, x.bottom))
  bore.plugs.filter((x) => x.isInHole).forEach((x) => add(x.top, x.bottom))
  bore.formationTops.forEach((x) => add(x.top))
  const strings = [...bore.strings, ...bore.completions.flatMap((x) => x.strings)]
  strings.filter((x) => x.isInHole).forEach((x) => add(x.topDepth, x.bottomDepth))
  bore.completions.forEach((completion) => completion.perforations.forEach((x) => add(x.top, x.bottom)))

  if (bottoms.length === 0) {
    return null
  }

  const bottom = Math.max(...bottoms)
  const alone = bore.kickOffPoint !== null && bore.parentWellboreId === null
  const top = alone ? Math.min(bore.kickOffPoint ?? 0, ...tops) : 0
  // A well recorded only at surface still needs some height to draw in.
  return { top, bottom: bottom > top ? bottom : top + 100 }
}

/** The part of the range to draw. Anything unusable (empty, reversed, outside the well) falls back to the whole range. */
export function resolveWindow(range: DepthWindow, from?: number, to?: number): DepthWindow {
  const usable = (value: number | undefined): value is number => typeof value === 'number' && Number.isFinite(value)
  const top = Math.min(Math.max(usable(from) ? from : range.top, range.top), range.bottom)
  const bottom = Math.max(Math.min(usable(to) ? to : range.bottom, range.bottom), range.top)
  return bottom - top >= 1 ? { top, bottom } : range
}

/** Depth in feet to distance down the drawing. Linear: equal footage, equal height. */
export function depthScale(window: DepthWindow, height: number): (depth: number) => number {
  const span = window.bottom - window.top
  return (depth) => ((depth - window.top) / span) * height
}

/** The least half-width anything is drawn at, so rods and small tubing stay visible. */
export const minimumHalfWidth = 1.5

/**
 * Diameter in inches to half-width in drawing units. The widest thing on the drawing takes
 * `halfWidth`; everything else is in proportion.
 */
export function widthScale(maxDiameter: number, halfWidth: number): (diameter: number) => number {
  const widest = maxDiameter > 0 ? maxDiameter : 1
  return (diameter) => Math.max(minimumHalfWidth, (diameter / widest) * halfWidth)
}

/** Round depths to label the axis with: between 5 and 12 of them, at 1, 2, 2.5 or 5 times a power of ten. */
export function axisTicks(window: DepthWindow): number[] {
  const span = window.bottom - window.top
  let step = 1
  outer: for (let power = -1; power < 7; power++) {
    for (const multiple of [1, 2, 2.5, 5]) {
      step = multiple * 10 ** power
      if (span / step <= 11) {
        break outer
      }
    }
  }

  const ticks: number[] = []
  for (let depth = Math.ceil(window.top / step) * step; depth <= window.bottom + step * 1e-9; depth += step) {
    ticks.push(Math.round(depth * 100) / 100)
  }
  return ticks
}
