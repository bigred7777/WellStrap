import { render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { PathPlot, plotScale } from './PathPlot'
import { pathPoints, point } from './testData'

describe('plotScale', () => {
  it('uses one scale for both directions, so a square stays square', () => {
    const scale = plotScale({ minX: 0, maxX: 1000, minY: 0, maxY: 1000 }, 500, 300)
    expect(scale.x(1000) - scale.x(0)).toBeCloseTo(scale.y(1000) - scale.y(0), 6)
    // The smaller room decides: 300 high less the margins.
    expect(scale.y(1000)).toBeLessThanOrEqual(300)
    expect(scale.x(1000)).toBeLessThanOrEqual(500)
  })

  it('still draws a path with no width or no height', () => {
    const scale = plotScale({ minX: 0, maxX: 0, minY: 0, maxY: 5000 }, 500, 300)
    expect(Number.isFinite(scale.x(0))).toBe(true)
    expect(Number.isFinite(scale.y(5000))).toBe(true)
  })
})

describe('PathPlot', () => {
  const polyline = (name: string) => document.querySelector(`polyline[data-path="${name}"]`)
  const pairs = (element: Element | null) => (element?.getAttribute('points') ?? '').trim().split(/\s+/).filter(Boolean)

  it('draws the section view with a point for every path point, deeper being lower', () => {
    render(<PathPlot kind="section" points={pathPoints()} label="Section view of the MWD survey" />)
    expect(screen.getByRole('img', { name: 'Section view of the MWD survey' })).toBeInTheDocument()
    const drawn = pairs(polyline('survey'))
    // The projected point is drawn apart, dashed.
    expect(drawn).toHaveLength(6)
    const [x0, y0] = drawn[0].split(',').map(Number)
    const [x1, y1] = drawn[1].split(',').map(Number)
    const [x5] = drawn[5].split(',').map(Number)
    expect(y1).toBeGreaterThan(y0)
    expect(x1).toBeCloseTo(x0, 6)
    expect(x5).toBeGreaterThan(x1)
    expect(pairs(polyline('projected'))).toHaveLength(2)
    expect(polyline('projected')).toHaveAttribute('stroke-dasharray')
  })

  it('draws the plan view with north up and the wellhead marked', () => {
    render(<PathPlot kind="plan" points={pathPoints()} label="Plan view" />)
    const drawn = pairs(polyline('survey'))
    const [, yStart] = drawn[0].split(',').map(Number)
    const [, yEnd] = drawn[5].split(',').map(Number)
    // The path runs north, which is up the page.
    expect(yEnd).toBeLessThan(yStart)
    expect(document.querySelector('[data-wellhead]')).toBeInTheDocument()
  })

  it('draws the plan dashed and the parent grey behind the survey', () => {
    const plan = pathPoints().map((x) => ({ ...x, east: (x.east ?? 0) + 50 }))
    render(<PathPlot kind="plan" points={pathPoints()} planPoints={plan} parentPoints={[point(0, 0), point(7400, 7400)]} label="Plan view" />)
    expect(polyline('plan')).toHaveAttribute('stroke-dasharray')
    expect(pairs(polyline('plan'))).toHaveLength(7)
    expect(polyline('parent')).toBeInTheDocument()
    expect(polyline('survey')).not.toHaveAttribute('stroke-dasharray')
  })

  it('marks both axes at one step, so a narrow plan view is not a pile of figures, and writes zero as 0', () => {
    // A lateral due north that drifts 60 ft east: 5,000 ft one way and next to nothing the other.
    const north = [point(0, 0), point(5000, 5000, 5000, { east: 60 })]
    const { container } = render(<PathPlot kind="plan" points={north} label="Plan view" />)
    const figures = [...container.querySelectorAll('text')].map((x) => x.textContent)
    expect(figures).not.toContain('-0')
    // North is marked every 1,000 ft; east, at the same step, has room only for its zero.
    expect(figures.filter((x) => x === '0')).toHaveLength(2)
    expect(figures).toEqual(expect.arrayContaining(['1,000', '5,000']))
    expect(figures).not.toContain('20')
    expect(figures).not.toContain('50')
  })

  it('draws nothing without points, or without positions', () => {
    const { container, rerender } = render(<PathPlot kind="section" points={[]} label="Section view" />)
    expect(container).toBeEmptyDOMElement()
    rerender(<PathPlot kind="section" points={[point(0, 0, null), point(500, 499.9, null)]} label="Section view" />)
    expect(container).toBeEmptyDOMElement()
  })
})
