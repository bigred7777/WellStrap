import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { FluidLevel } from './api'
import { FluidLevelChart } from './FluidLevelChart'

const level = (date: string, depth: number, more: Partial<FluidLevel> = {}): FluidLevel => ({
  id: `fl-${date}`,
  completionId: 'comp-1',
  date,
  depth,
  kind: 1,
  isStable: true,
  comments: null,
  ...more,
})
const one = [{ id: 'comp-1', label: 'Completion 1 · San Andres' }]
const producing = [level('2026-10-01', 3900), level('2026-06-01', 3750), level('2026-02-01', 3600)]
const marks = (container: HTMLElement, key: string, more = '') => [...container.querySelectorAll(`[data-series="${key}"] [data-mark]${more}`)]

describe('FluidLevelChart', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('joins the producing levels, with the deeper level lower on the page', () => {
    const { container } = render(<FluidLevelChart completions={one} levels={producing} />)

    const section = screen.getByRole('region', { name: 'Fluid level over time' })
    expect(within(section).getByRole('img')).toHaveAccessibleName(
      /^Fluid level over time, Feb 1, 2026 to Oct 1, 2026\. Producing level: latest 3,900 on Oct 1, 2026, deepest 3,900 on Oct 1, 2026\./,
    )
    expect(container.querySelectorAll('[data-series="producing"] [data-segment]')).toHaveLength(1)
    const [first, , last] = marks(container, 'producing').map((x) => Number(x.getAttribute('data-y')))
    expect(last).toBeGreaterThan(first)
    expect(screen.getByText('depth to fluid, ft')).toBeInTheDocument()
    expect(screen.queryByRole('group', { name: 'Scale' })).not.toBeInTheDocument()
  })

  it('draws a static level as an open mark that is not joined', () => {
    const { container } = render(<FluidLevelChart completions={one} levels={[...producing, level('2026-04-01', 2900, { kind: 2 })]} />)

    expect(marks(container, 'static', '[data-open]')).toHaveLength(1)
    expect(container.querySelectorAll('[data-series="static"] [data-segment]')).toHaveLength(0)
    expect(container.querySelectorAll('[data-series="producing"] [data-segment]')).toHaveLength(1)
    expect(within(screen.getByRole('table')).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Date', 'Producing level', 'Static level'])
  })

  it('has no static series when there is no static level', () => {
    const { container } = render(<FluidLevelChart completions={one} levels={producing} />)
    expect(container.querySelector('[data-series="static"]')).toBeNull()
    expect(screen.queryByRole('checkbox')).not.toBeInTheDocument()
  })

  it('puts a question mark beside a level that was not stable', () => {
    const { container } = render(<FluidLevelChart completions={one} levels={[producing[0], { ...producing[1], isStable: false }, producing[2]]} />)

    expect(container.querySelectorAll('[data-mark-text]')).toHaveLength(1)
    expect(container.querySelector('[data-mark-text]')).toHaveTextContent('?')
    expect(screen.getByText('? beside a mark: the shot was not stable')).toBeInTheDocument()
    expect(within(screen.getByRole('table')).getAllByRole('row')[2]).toHaveTextContent('not stable')
  })

  it('leaves out levels older than the range', async () => {
    const { container } = render(<FluidLevelChart completions={one} levels={[...producing, level('2024-01-01', 3300)]} />)
    expect(marks(container, 'producing')).toHaveLength(4)

    await userEvent.click(screen.getByRole('button', { name: '1 year' }))
    expect(marks(container, 'producing')).toHaveLength(3)
  })

  it('needs two levels in the range', async () => {
    render(<FluidLevelChart completions={one} levels={[producing[0], level('2024-01-01', 3300)]} />)
    await userEvent.click(screen.getByRole('button', { name: '1 year' }))

    expect(screen.queryByRole('img')).not.toBeInTheDocument()
    expect(screen.getByText('A graph needs at least two fluid levels in this range.')).toBeInTheDocument()
  })

  it('is not there for a well with fewer than two levels', () => {
    const { container } = render(<FluidLevelChart completions={one} levels={[producing[0]]} />)
    expect(container).toBeEmptyDOMElement()
  })

  it('draws one completion at a time', async () => {
    const completions = [...one, { id: 'comp-2', label: 'Completion 2' }]
    const upper = [level('2026-09-01', 2100, { completionId: 'comp-2' }), level('2026-08-01', 2000, { completionId: 'comp-2' })]
    const { container } = render(<FluidLevelChart completions={completions} levels={[...producing, ...upper]} />)

    expect(marks(container, 'producing')).toHaveLength(3)
    await userEvent.selectOptions(screen.getByLabelText('Completion'), 'comp-2')
    expect(marks(container, 'producing')).toHaveLength(2)
    expect(screen.getByRole('img')).toHaveAccessibleName(/^Fluid level over time, Completion 2, /)
  })
})
