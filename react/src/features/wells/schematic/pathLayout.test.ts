import { describe, expect, it } from 'vitest'
import { pathPoints } from '../surveys/testData'
import type { SchematicItem, SchematicLayout } from './layout'
import { layoutAlongPath, pointAt } from './pathLayout'

const item = (key: string, kind: SchematicItem['kind'], top: number, bottom: number, inner: number, outer: number): SchematicItem => ({
  key, part: 0, kind, recordId: key, name: key, tab: 'strings', top, bottom, y1: 0, y2: 0, cx: 410, inner, outer,
  assumed: false, muted: false, warning: null, facts: [],
})

const straight = (items: SchematicItem[], top = 0, bottom = 13520): SchematicLayout => ({
  width: 820, height: 1100, centre: 410, maxHalfWidth: 120, window: { top, bottom }, ticks: [], items, labels: [], assumed: [], empty: false,
})

const size = { width: 820, height: 1100 }
const xs = (points: [number, number][]) => points.map((p) => p[0])
const ys = (points: [number, number][]) => points.map((p) => p[1])
const span = (values: number[]) => Math.max(...values) - Math.min(...values)

describe('pointAt', () => {
  const points = pathPoints()

  it('gives a path point back at its own depth', () => {
    expect(pointAt(points, 11220)).toMatchObject({ x: 3492.96, y: 7972.96, angle: 90, inclination: 90, projected: false })
  })

  it('goes in a straight line between two points', () => {
    expect(pointAt(points, 3700)).toMatchObject({ x: 0, y: 3700, angle: 0, projected: false })
    const inTheCurve = pointAt(points, 7625)
    expect(inTheCurve.x).toBeCloseTo(83.91, 2)
    expect(inTheCurve.y).toBeCloseTo(7602.57, 2)
    expect(inTheCurve.inclination).toBeCloseTo(22.5, 5)
    expect(inTheCurve.angle).toBeCloseTo((Math.atan2(167.82, 405.14) * 180) / Math.PI, 5)
  })

  it('stops at the ends of the path', () => {
    expect(pointAt(points, -5)).toMatchObject({ x: 0, y: 0, projected: false })
    expect(pointAt(points, 14000)).toMatchObject({ x: 5792.96, y: 7972.96, angle: 90, projected: true })
  })

  it('flags only what lies below the last station', () => {
    expect(pointAt(points, 13400).projected).toBe(false)
    expect(pointAt(points, 13460).projected).toBe(true)
  })

  it('makes do with one point or none', () => {
    expect(pointAt([], 100)).toEqual({ x: 0, y: 100, angle: 0, inclination: 0, projected: false })
    expect(pointAt([points[1]], 100)).toMatchObject({ x: 0, y: 7400, angle: 0 })
  })
})

describe('layoutAlongPath', () => {
  const points = pathPoints()
  const casing = item('casing:1', 'casing', 0, 7400, 50, 60)
  const liner = item('casing:2', 'casing', 9000, 10000, 30, 36)
  const perforation = item('perforation:1', 'perforation', 11220, 11340, 30, 44)
  const mark = item('depth-mark:td:1', 'depth-mark', 13520, 13520, 0, 60)

  const place = (layout: ReturnType<typeof layoutAlongPath>, depth: number) => {
    const at = pointAt(points, depth)
    return [layout.origin[0] + at.x * layout.scale, layout.origin[1] + at.y * layout.scale]
  }
  const close = (actual: number[], expected: number[]) => actual.forEach((value, index) => expect(value).toBeCloseTo(expected[index], 6))

  it('uses one scale down and across, and fits the drawing', () => {
    const layout = layoutAlongPath(straight([casing, liner]), points, size)
    const [down, across] = [layout.bands[0].centre, layout.bands[1].centre]
    expect((down.at(-1)![1] - down[0][1]) / 7400).toBeCloseTo(layout.scale, 9)
    expect((across.at(-1)![0] - across[0][0]) / 1000).toBeCloseTo(layout.scale, 9)
    expect(layout.width).toBe(820)
    expect(layout.height).toBeLessThanOrEqual(1100)
    for (const band of layout.bands) {
      expect(Math.min(...xs(band.polygon))).toBeGreaterThanOrEqual(0)
      expect(Math.max(...xs(band.polygon))).toBeLessThanOrEqual(layout.width)
      expect(Math.max(...ys(band.polygon))).toBeLessThanOrEqual(layout.height)
    }
  })

  it('starts and ends a band at the path points of its top and bottom', () => {
    const layout = layoutAlongPath(straight([casing, liner]), points, size)
    close(layout.bands[0].centre[0], place(layout, 0))
    close(layout.bands[0].centre.at(-1)!, place(layout, 7400))
    close(layout.bands[1].centre[0], place(layout, 9000))
    close(layout.bands[1].centre.at(-1)!, place(layout, 10000))
  })

  it('draws a band upright in the vertical part and level in the lateral, as wide as its item', () => {
    // It ends above the kick-off, where its end is square; at a bend an end is cut on the mitre.
    const layout = layoutAlongPath(straight([item('casing:1', 'casing', 0, 7000, 50, 60), liner]), points, size)
    const [upright, level] = layout.bands
    expect(span(xs(upright.polygon))).toBeCloseTo(2 * 60 * layout.widthFactor, 6)
    expect(span(ys(upright.polygon))).toBeCloseTo(7000 * layout.scale, 6)
    expect(span(ys(level.polygon))).toBeCloseTo(2 * 36 * layout.widthFactor, 6)
    expect(span(xs(level.polygon))).toBeCloseTo(1000 * layout.scale, 6)
    // A casing is two walls, each as thick as the straight view draws it.
    expect(upright.walls).toHaveLength(2)
    expect(span(xs(upright.walls[0]))).toBeCloseTo(10 * layout.widthFactor, 6)
  })

  it('keeps the widest thing narrow enough to read the curve', () => {
    const layout = layoutAlongPath(straight([casing]), points, size)
    expect(120 * layout.widthFactor).toBeLessThanOrEqual(18)
  })

  it('puts a perforation where the hole is at its depth, at the hole\'s angle', () => {
    const layout = layoutAlongPath(straight([perforation]), points, size)
    const band = layout.bands[0]
    close(band.centre[0], place(layout, 11220))
    expect(band.angle).toBe(90)
    expect(band.lines.length).toBeGreaterThan(0)
    // Its ticks run across the hole: straight up and down in a level lateral.
    for (const [a, b] of band.lines) {
      expect(a[0]).toBeCloseTo(b[0], 6)
    }
  })

  it('draws a depth mark across the hole', () => {
    const layout = layoutAlongPath(straight([mark]), points, size)
    const [a, b] = layout.bands[0].lines[0]
    expect(a[0]).toBeCloseTo(b[0], 6)
    expect(Math.abs(a[1] - b[1])).toBeGreaterThan(2 * 60 * layout.widthFactor)
  })

  it('draws only what the depth window shows', () => {
    const shallow = item('casing:0', 'casing', 0, 5000, 70, 80)
    const layout = layoutAlongPath(straight([shallow, casing, liner], 6800, 13520), points, size)
    expect(layout.bands.map((x) => x.key)).toEqual(['casing:1', 'casing:2'])
    close(layout.bands[0].centre[0], place(layout, 6800))
    // Zoomed in on the curve, the scale is larger than for the whole well.
    expect(layoutAlongPath(straight([casing], 6800, 9100), points, size).scale).toBeGreaterThan(layout.scale * 2)
  })

  it('marks measured depth every 1,000 ft along the hole', () => {
    const layout = layoutAlongPath(straight([casing]), points, size)
    expect(layout.depthTicks.map((x) => x.depth)).toEqual([1000, 2000, 3000, 4000, 5000, 6000, 7000, 8000, 9000, 10000, 11000, 12000, 13000])
    const nine = layout.depthTicks.find((x) => x.depth === 9000)!
    close([nine.x, nine.y], place(layout, 9000))
    expect(layoutAlongPath(straight([casing], 6800, 9100), points, size).depthTicks.map((x) => x.depth)).toEqual([7000, 8000, 9000])
  })

  it('gives both axes ticks in feet at the same scale', () => {
    const layout = layoutAlongPath(straight([casing]), points, size)
    expect(layout.tvdTicks.length).toBeGreaterThan(1)
    expect(layout.sectionTicks.length).toBeGreaterThan(1)
    const [t1, t2] = layout.tvdTicks
    const [s1, s2] = layout.sectionTicks
    expect((t2.y - t1.y) / (t2.value - t1.value)).toBeCloseTo(layout.scale, 9)
    expect((s2.x - s1.x) / (s2.value - s1.value)).toBeCloseTo(layout.scale, 9)
    // Zero is written "0", never "-0".
    expect([...layout.tvdTicks, ...layout.sectionTicks].some((tick) => Object.is(tick.value, -0))).toBe(false)
    expect(layout.sectionTicks.map((tick) => tick.value)).toContain(0)
  })

  it('says where the projected part begins', () => {
    expect(layoutAlongPath(straight([casing]), points, size).projectedFrom).toBe(13400)
    expect(layoutAlongPath(straight([casing]), points.slice(0, -1), size).projectedFrom).toBeNull()
    // Zoomed in above the last station, nothing shown is projected.
    expect(layoutAlongPath(straight([casing], 0, 9000), points, size).projectedFrom).toBeNull()
    const layout = layoutAlongPath(straight([casing]), points, size)
    close(layout.line.projected[0], place(layout, 13400))
    close(layout.line.surveyed.at(-1)!, place(layout, 13400))
  })

  it('still lays out a hole that goes nowhere sideways', () => {
    const down = [pathPoints()[0], pathPoints()[1]]
    const layout = layoutAlongPath(straight([casing], 0, 7400), down, size)
    expect(Number.isFinite(layout.scale)).toBe(true)
    expect(layout.scale).toBeGreaterThan(0)
    expect(layout.bands[0].polygon.flat().every(Number.isFinite)).toBe(true)
  })
})
