import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it } from 'vitest'
import { Choice } from './Choice'
import { TimeChart, plot, type ChartSeries } from './TimeChart'

const days = ['2026-12-01', '2026-12-02', '2026-12-03', '2026-12-04', '2026-12-05']
const series = (key: string, kind: ChartSeries['kind'], values: (number | null)[], more: Partial<ChartSeries> = {}): ChartSeries => ({
  key,
  kind,
  label: `${key[0].toUpperCase()}${key.slice(1)}, bbl/d`,
  points: values.map((value, index) => ({ date: days[index], value })),
  ...more,
})

const show = (list: ChartSeries[], more: Partial<Parameters<typeof TimeChart>[0]> = {}) =>
  render(<TimeChart title="Production history" from={days[0]} to={days[list[0].points.length - 1]} series={list} unit="per day" {...more} />)

const all = (container: HTMLElement, selector: string) => [...container.querySelectorAll(selector)]

describe('TimeChart', () => {
  it('breaks the line at a gap', () => {
    const { container } = show([series('oil', 'oil', [1, 2, null, 4, 5])])
    expect(all(container, '[data-segment]')).toHaveLength(2)
    expect(all(container, '[data-mark]')).toHaveLength(4)
  })

  it('draws a lone point as a mark', () => {
    const { container } = show([series('oil', 'oil', [null, 3, null])])
    expect(all(container, '[data-segment]')).toHaveLength(0)
    expect(all(container, '[data-mark]')).toHaveLength(1)
  })

  it('draws one point on one day without losing its place', () => {
    const { container } = show([series('oil', 'oil', [7])])
    expect(all(container, '[data-mark]')).toHaveLength(1)
    expect(container.querySelector('svg')!.outerHTML).not.toContain('NaN')
  })

  it('draws a flat series', () => {
    const { container } = show([series('oil', 'oil', [5, 5, 5])])
    expect(all(container, '[data-segment]')).toHaveLength(1)
    expect(container.querySelector('svg')!.outerHTML).not.toContain('NaN')
  })

  it('puts a zero on the bottom edge of a log scale with an open mark', () => {
    const { container } = show([series('oil', 'oil', [10, 0, 20])], { scale: 'log' })
    const marks = all(container, '[data-mark]')
    expect(marks).toHaveLength(3)
    expect(marks[1]).toHaveAttribute('data-open')
    expect(marks[0]).not.toHaveAttribute('data-open')
    expect(Number(marks[1].getAttribute('data-y'))).toBe(plot.bottom)
    expect(screen.getByText(/0 shown at the bottom edge/)).toBeInTheDocument()
  })

  it('leaves a gap for a missing value on a log scale', () => {
    const { container } = show([series('oil', 'oil', [10, null, 20])], { scale: 'log' })
    expect(all(container, '[data-segment]')).toHaveLength(0)
    expect(all(container, '[data-mark]')).toHaveLength(2)
    expect(screen.queryByText(/0 shown at the bottom edge/)).not.toBeInTheDocument()
  })

  it('switches a series off and keeps the last one on', async () => {
    const { container } = show([series('oil', 'oil', [1, 2, 3]), series('water', 'water', [4, 5, 6])])
    expect(container.querySelector('[data-series="water"]')).not.toBeNull()

    await userEvent.click(screen.getByRole('checkbox', { name: 'Show Water, bbl/d' }))

    expect(container.querySelector('[data-series="water"]')).toBeNull()
    expect(container.querySelector('[data-series="oil"]')).not.toBeNull()
    expect(screen.getByRole('checkbox', { name: 'Show Oil, bbl/d' })).toBeDisabled()

    await userEvent.click(screen.getByRole('checkbox', { name: 'Show Water, bbl/d' }))
    expect(container.querySelector('[data-series="water"]')).not.toBeNull()
    expect(screen.getByRole('checkbox', { name: 'Show Oil, bbl/d' })).toBeEnabled()
  })

  it('has no switch when there is one series', () => {
    show([series('oil', 'oil', [1, 2, 3])])
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('runs depth downward', () => {
    const { container } = show([series('level', 'level', [3000, 4000])], { depth: true })
    const [shallow, deep] = all(container, '[data-mark]').map((x) => Number(x.getAttribute('data-y')))
    expect(deep).toBeGreaterThan(shallow)
  })

  it('runs volume upward', () => {
    const { container } = show([series('oil', 'oil', [10, 40])])
    const [small, large] = all(container, '[data-mark]').map((x) => Number(x.getAttribute('data-y')))
    expect(large).toBeLessThan(small)
  })

  it('does not join a series that is not joined, and draws its marks open', () => {
    const { container } = show([series('static', 'level', [1, 2, 3], { joined: false })])
    expect(all(container, '[data-segment]')).toHaveLength(0)
    expect(all(container, '[data-mark][data-open]')).toHaveLength(3)
  })

  it('shows an unjoined series in the legend by its own mark', () => {
    const { container } = show([series('producing', 'level', [1, 2, 3]), series('static', 'level', [1, 2, 3], { joined: false })])
    const swatches = container.querySelectorAll('figcaption svg')
    expect(swatches[0].querySelector('line')).not.toBeNull()
    expect(swatches[1].querySelector('line')).toBeNull()
    expect(swatches[1].querySelector('rect')).not.toBeNull()
  })

  it('draws an open mark and a mark text where a point asks', () => {
    const list = [series('oil', 'oil', [1, 2, 3])]
    list[0].points[1] = { ...list[0].points[1], open: true, mark: '?', note: 'not stable' }
    const { container } = show(list)
    expect(all(container, '[data-open]')).toHaveLength(1)
    expect(container.querySelector('[data-mark-text]')).toHaveTextContent('?')
  })

  it('draws steps and shading', () => {
    const { container } = show([series('oil', 'oil', [1, 2, 3, 4, 5])], {
      steps: [{ key: 'target', kind: 'oil', label: 'Oil target', spans: [{ from: days[1], to: days[3], value: 3 }] }],
      shaded: [{ from: days[2], to: days[2] }],
      shadedLabel: 'Shaded: days not allocated',
    })
    expect(all(container, '[data-step]')).toHaveLength(1)
    expect(all(container, '[data-shaded]')).toHaveLength(1)
    expect(screen.getByText('Oil target')).toBeInTheDocument()
    expect(screen.getByText('Shaded: days not allocated')).toBeInTheDocument()
  })

  it('leaves marks off a long daily line but keeps the open ones', () => {
    const many = Array.from({ length: 90 }, (_, index) => `2026-${String(9 + Math.floor((12 + index) / 30)).padStart(2, '0')}-${String(((12 + index) % 30) + 1).padStart(2, '0')}`)
    const points = many.map((date, index) => ({ date, value: index + 1, open: index === 4 }))
    const { container } = render(
      <TimeChart title="t" from={many[0]} to={many[89]} series={[{ key: 'oil', kind: 'oil', label: 'Oil', points }]} unit="per day" />,
    )
    expect(all(container, '[data-mark]')).toHaveLength(1)
    expect(all(container, '[data-segment]')).toHaveLength(1)
  })

  it('has every point in its figures table', () => {
    show([series('oil', 'oil', [1.5, null, 3]), series('water', 'water', [4, 5, 6])])
    const table = screen.getByRole('table', { name: /Production history/ })
    const rows = within(table).getAllByRole('row')
    expect(rows).toHaveLength(4)
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Date', 'Oil, bbl/d', 'Water, bbl/d'])
    expect(within(rows[1]).getAllByRole('cell').map((x) => x.textContent)).toEqual(['1.5', '4'])
    expect(within(rows[1]).getByRole('rowheader')).toHaveTextContent('Dec 1, 2026')
    expect(within(rows[2]).getAllByRole('cell').map((x) => x.textContent)).toEqual(['—', '5'])
  })

  it('puts notes in the figures table', () => {
    const list = [series('oil', 'oil', [1, 2])]
    list[0].points[1] = { ...list[0].points[1], note: 'rests on 12 of 30 days' }
    show(list)
    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Date', 'Oil, bbl/d', 'Notes'])
    expect(within(rows[2]).getAllByRole('cell')[1]).toHaveTextContent('rests on 12 of 30 days')
  })

  it('says which series a note belongs to when there are several', () => {
    const list = [series('oil', 'oil', [1, 2]), series('water', 'water', [3, 4])]
    list[0].points[1] = { ...list[0].points[1], note: 'rests on 12 of 30 days' }
    show(list)
    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(within(rows[2]).getAllByRole('cell')[2]).toHaveTextContent('Oil: rests on 12 of 30 days')
  })

  it('says a note once when every series has the same one', () => {
    const list = [series('oil', 'oil', [1, 2]), series('water', 'water', [3, 4])]
    list[0].points[1] = { ...list[0].points[1], note: 'not used for allocation' }
    list[1].points[1] = { ...list[1].points[1], note: 'not used for allocation' }
    show(list)
    const cell = within(within(screen.getByRole('table')).getAllByRole('row')[2]).getAllByRole('cell')[2]
    expect(cell.textContent).toBe('not used for allocation')
  })

  it('can be scrolled sideways on a narrow screen instead of shrinking to nothing', () => {
    const { container } = show([series('oil', 'oil', [1, 2, 3])])
    expect(container.querySelector('svg')!.parentElement!.className).toContain('overflow-x-auto')
    expect(container.querySelector('svg')!.getAttribute('class')).toContain('min-w-[640px]')
  })

  it('says what it shows in its name', () => {
    show([series('oil', 'oil', [1, 9, 3]), series('water', 'water', [4, 5, 6])])
    const name = screen.getByRole('img').getAttribute('aria-label')!
    expect(name).toContain('Production history')
    expect(name).toContain('Dec 1, 2026 to Dec 3, 2026')
    expect(name).toContain('Oil, bbl/d: latest 3 on Dec 3, 2026, highest 9 on Dec 2, 2026')
    expect(name).toContain('Water, bbl/d: latest 6 on Dec 3, 2026')
  })

  it('is laid out for paper', () => {
    const { container } = show([series('oil', 'oil', [1, 2, 3]), series('water', 'water', [4, 5, 6])])
    // The picture and its legend stay on one sheet; the table of figures may run on.
    const drawing = container.querySelector('[data-drawing]')!
    expect(drawing.className).toContain('break-inside-avoid')
    expect(drawing.querySelector('svg')).not.toBeNull()
    expect(drawing.querySelector('figcaption')).not.toBeNull()
    expect(drawing.querySelector('table')).toBeNull()
    expect(drawing.querySelector('figcaption')!.className).toContain('print:grayscale')
    expect(screen.getAllByRole('checkbox')[0].className).toContain('print:hidden')
    expect(screen.getByRole('table').closest('div')!.className).toContain('sr-only')
    expect(screen.getByRole('table').closest('div')!.className).toContain('print:not-sr-only')
  })
})

describe('Choice', () => {
  it('is a group of pressed and unpressed buttons', async () => {
    const picked: string[] = []
    render(
      <Choice
        label="Scale"
        value="linear"
        onChange={(x) => picked.push(x)}
        options={[
          { value: 'linear', label: 'Linear' },
          { value: 'log', label: 'Log' },
        ]}
      />,
    )
    const group = screen.getByRole('group', { name: 'Scale' })
    expect(group.className).toContain('print:hidden')
    expect(within(group).getByRole('button', { name: 'Linear' })).toHaveAttribute('aria-pressed', 'true')
    await userEvent.click(within(group).getByRole('button', { name: 'Log' }))
    expect(picked).toEqual(['log'])
  })
})
