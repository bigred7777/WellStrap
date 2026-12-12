import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { entryCompletion, wellTest } from '@/features/gauging/entryTestData'
import { TestsChart } from './TestsChart'

const one = [entryCompletion(1)]
const three = [
  wellTest('2026-12-08', { id: 't3', oilRate: 18, waterRate: 6.4, gasRate: 60 }),
  wellTest('2026-11-12', { id: 't2', oilRate: 18.4, waterRate: 6, gasRate: 62 }),
  wellTest('2026-10-14', { id: 't1', oilRate: 9.1, waterRate: 2.2, gasRate: 31, useForAllocation: false }),
]
const marks = (container: HTMLElement, key: string, more = '') => container.querySelectorAll(`[data-series="${key}"] [data-mark]${more}`)

describe('TestsChart', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('draws the rates of each test', () => {
    const { container } = render(<TestsChart completions={one} tests={three} />)

    const section = screen.getByRole('region', { name: 'Tests over time' })
    expect(within(section).getByRole('img')).toHaveAccessibleName(/^Tests over time, Oct 14, 2026 to Dec 8, 2026\. Oil, bbl\/d: latest 18 on Dec 8, 2026, highest 18\.4 on Nov 12, 2026\./)
    expect(within(section).getAllByRole('checkbox').map((x) => x.getAttribute('aria-label'))).toEqual(['Show Oil, bbl/d', 'Show Water, bbl/d', 'Show Gas, MCF/d'])
    for (const key of ['oil', 'water', 'gas']) {
      expect(marks(container, key)).toHaveLength(3)
    }
    expect(within(screen.getByRole('group', { name: 'Range' })).getAllByRole('button').map((x) => `${x.textContent}${x.getAttribute('aria-pressed') === 'true' ? '*' : ''}`)).toEqual(['1 year', '3 years*', 'All'])
    expect(screen.getByRole('group', { name: 'Scale' })).toBeInTheDocument()
  })

  it('draws a test not used for allocation with an open mark and says so', () => {
    const { container } = render(<TestsChart completions={one} tests={three} />)

    expect(marks(container, 'oil', '[data-open]')).toHaveLength(1)
    expect(screen.getByText('Open mark: a test not used for allocation')).toBeInTheDocument()
    expect(within(screen.getByRole('table')).getAllByRole('row')[1]).toHaveTextContent('not used for allocation')
  })

  it('does not mention open marks when every test is used', () => {
    render(<TestsChart completions={one} tests={three.slice(0, 2)} />)
    expect(screen.queryByText(/Open mark/)).not.toBeInTheDocument()
  })

  it('leaves out tests older than the range', async () => {
    const old = wellTest('2024-06-01', { id: 't0', oilRate: 30, waterRate: 1, gasRate: 90 })
    const { container } = render(<TestsChart completions={one} tests={[...three, old]} />)
    expect(marks(container, 'oil')).toHaveLength(4)

    await userEvent.click(screen.getByRole('button', { name: '1 year' }))
    expect(marks(container, 'oil')).toHaveLength(3)

    await userEvent.click(screen.getByRole('button', { name: 'All' }))
    expect(marks(container, 'oil')).toHaveLength(4)
  })

  it('reaches back three years and no further by default', () => {
    const ancient = wellTest('2023-12-07', { id: 't0', oilRate: 30, waterRate: 1, gasRate: 90 })
    const { container } = render(<TestsChart completions={one} tests={[...three, ancient]} />)
    expect(marks(container, 'oil')).toHaveLength(3)
  })

  it('switches to a log scale', async () => {
    render(<TestsChart completions={one} tests={three} />)
    await userEvent.click(screen.getByRole('button', { name: 'Log' }))
    expect(screen.getByText('per day, log scale')).toBeInTheDocument()
  })

  it('needs two tests in the range', async () => {
    render(<TestsChart completions={one} tests={[three[0], wellTest('2024-06-01', { id: 't0' })]} />)
    expect(screen.getByRole('img')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: '1 year' }))
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
    expect(screen.getByText('A graph needs at least two tests in this range.')).toBeInTheDocument()
  })

  it('is not there at all for a well with fewer than two tests', () => {
    const { container } = render(<TestsChart completions={one} tests={[three[0]]} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('draws one completion at a time', async () => {
    const completions = [
      entryCompletion(1, { name: 'Mesa Verde Unit # 1 · Lower zone' }),
      entryCompletion(2, { name: 'Mesa Verde Unit # 1 · Upper zone' }),
    ]
    const upper = [
      wellTest('2026-12-01', { id: 'u1', completionId: 'comp-2', oilRate: 3 }),
      wellTest('2026-11-01', { id: 'u2', completionId: 'comp-2', oilRate: 4 }),
    ]
    const { container } = render(<TestsChart completions={completions} tests={[...three, ...upper]} />)

    const select = screen.getByLabelText('Completion')
    expect(within(select).getAllByRole('option').map((x) => x.textContent)).toEqual(['Lower zone', 'Upper zone'])
    expect(marks(container, 'oil')).toHaveLength(3)

    await userEvent.selectOptions(select, 'comp-2')
    expect(marks(container, 'oil')).toHaveLength(2)
    expect(screen.getByRole('img')).toHaveAccessibleName(/^Tests over time, Upper zone, Nov 1, 2026 to Dec 1, 2026/)
  })
})
