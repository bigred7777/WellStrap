import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { describe, expect, it } from 'vitest'
import type { WellHistory } from '@/features/production/api'
import { historyPoint, wellHistory } from '@/features/production/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { historySeries, ProductionHistory, targetSteps } from './ProductionHistory'

const granted = { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Production': true }, route: '/wells/well-1/production' }

function answer(of: (range: number) => WellHistory = () => wellHistory()) {
  const asked: number[] = []
  server.use(
    http.get('*/api/app/production/well-1/well-history', ({ request }) => {
      const range = Number(new URL(request.url).searchParams.get('Range'))
      asked.push(range)
      return HttpResponse.json(of(range))
    }),
  )
  return asked
}

const months = (overrides: Partial<WellHistory> = {}) =>
  wellHistory({
    range: 2,
    monthly: true,
    from: '2024-01-01',
    points: [
      historyPoint('2026-10-01', { oil: 4.11, oilDays: 31, waterDays: 31, gasDays: 31, days: 31 }),
      historyPoint('2026-11-01', { oil: 5.41, oilDays: 12, waterDays: 30, gasDays: 30, days: 30 }),
    ],
    ...overrides,
  })

const pressed = (group: string) =>
  within(screen.getByRole('group', { name: group })).getAllByRole('button').find((x) => x.getAttribute('aria-pressed') === 'true')?.textContent

describe('ProductionHistory', () => {
  it('draws ninety days of oil, water and gas with a choice of range and scale', async () => {
    const asked = answer()
    const { container } = renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, granted)

    const section = await screen.findByRole('region', { name: 'Production history' })
    const chart = await within(section).findByRole('img')
    expect(asked).toEqual([0])
    expect(within(screen.getByRole('group', { name: 'Range' })).getAllByRole('button').map((x) => x.textContent)).toEqual(['90 days', '1 year', '3 years', 'All'])
    expect(within(screen.getByRole('group', { name: 'Scale' })).getAllByRole('button').map((x) => x.textContent)).toEqual(['Linear', 'Log'])
    expect(pressed('Range')).toBe('90 days')
    expect(pressed('Scale')).toBe('Linear')
    expect(within(section).getAllByRole('checkbox').map((x) => x.getAttribute('aria-label'))).toEqual(['Show Oil, bbl/d', 'Show Water, bbl/d', 'Show Gas, MCF/d'])
    expect(chart).toHaveAccessibleName(/Production history, Sep 10, 2026 to Dec 8, 2026\. Oil, bbl\/d: latest 5\.21 on Dec 8, 2026, highest 5\.44 on Dec 5, 2026\./)
    // The day that was not allocated breaks each line: a lone first day, then two days joined.
    expect(container.querySelectorAll('[data-series="oil"] [data-segment]')).toHaveLength(1)
    expect(container.querySelectorAll('[data-series="oil"] [data-mark]')).toHaveLength(3)
  })

  it('asks again for another range and keeps range and scale in the address', async () => {
    const asked = answer((range) => (range === 2 ? months() : wellHistory()))
    const { router } = renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, granted)
    await screen.findByRole('img')

    await userEvent.click(screen.getByRole('button', { name: '3 years' }))
    await waitFor(() => expect(asked).toEqual([0, 2]))
    expect(router.state.location.search).toEqual({ range: 'years3' })
    await waitFor(() => expect(screen.getByRole('img')).toHaveAccessibleName(/Jan 2024 to Dec 2026/))

    await userEvent.click(screen.getByRole('button', { name: 'Log' }))
    expect(router.state.location.search).toEqual({ range: 'years3', scale: 'log' })
    expect(screen.getByText('per day, log scale')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: '90 days' }))
    await userEvent.click(screen.getByRole('button', { name: 'Linear' }))
    expect(router.state.location.search).toEqual({})
  })

  it('opens with the range and scale in the address, and leaves the gross or net choice there', async () => {
    const asked = answer(() => months({ range: 3 }))
    const { router } = renderWithProviders(<ProductionHistory wellId="well-1" net />, { ...granted, route: '/wells/well-1/production?view=net&range=all&scale=log' })

    await screen.findByRole('img')
    expect(asked).toEqual([3])
    expect(pressed('Range')).toBe('All')
    expect(pressed('Scale')).toBe('Log')

    await userEvent.click(screen.getByRole('button', { name: '1 year' }))
    expect(router.state.location.search).toEqual({ view: 'net', range: 'year1', scale: 'log' })
  })

  it('marks a month that rests on part of its days', async () => {
    answer(() => months())
    const { container } = renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, { ...granted, route: '/wells/well-1/production?range=years3' })

    await screen.findByRole('img')
    expect(container.querySelectorAll('[data-series="oil"] [data-open]')).toHaveLength(1)
    expect(container.querySelectorAll('[data-series="water"] [data-open]')).toHaveLength(0)
    expect(screen.getByText('Open mark: a month resting on part of its days')).toBeInTheDocument()
    const rows = within(screen.getByRole('table')).getAllByRole('row')
    expect(within(rows[2]).getByRole('rowheader')).toHaveTextContent('Nov 2026')
    expect(rows[2]).toHaveTextContent('Oil: rests on 12 of 30 days')
  })

  it('draws the target in gross and says why not in net', async () => {
    answer(() => wellHistory({ targets: [{ id: 't1', completionId: 'comp-1', from: '2026-01-01', to: null, oil: 5.5, water: 17, gas: null }] }))
    const first = renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, granted)
    await screen.findByRole('img')
    expect(first.container.querySelectorAll('[data-step]')).toHaveLength(2)
    expect(screen.getByText('Oil target')).toBeInTheDocument()
    expect(screen.getByText('Water target')).toBeInTheDocument()
    expect(screen.queryByText('Gas target')).not.toBeInTheDocument()
    first.unmount()

    const second = renderWithProviders(<ProductionHistory wellId="well-1" net />, granted)
    await screen.findByRole('img')
    expect(second.container.querySelectorAll('[data-step]')).toHaveLength(0)
    expect(screen.getByText('Targets are gross and are not drawn in Net')).toBeInTheDocument()
    expect(screen.getByRole('img')).toHaveAccessibleName(/Net production history.*Net oil, bbl\/d: latest 4\.46/)
  })

  it('says when nothing was allocated in the range', async () => {
    answer(() => wellHistory({ points: [] }))
    renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, granted)

    expect(await screen.findByText('Nothing was allocated to this well in this range.')).toBeInTheDocument()
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
    expect(screen.getByRole('group', { name: 'Range' })).toBeInTheDocument()
  })

  it('says when every net figure is blank', async () => {
    answer(() => wellHistory({ points: [historyPoint('2026-12-07', { netOil: null, netWater: null, netGas: null })] }))
    renderWithProviders(<ProductionHistory wellId="well-1" net />, granted)

    expect(await screen.findByText('There is nothing to draw: the net figure is blank on every day.')).toBeInTheDocument()
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
  })

  it('shows a failure to read the history', async () => {
    server.use(http.get('*/api/app/production/well-1/well-history', () => HttpResponse.json({ error: { message: 'The history could not be read.' } }, { status: 500 })))
    renderWithProviders(<ProductionHistory wellId="well-1" net={false} />, granted)

    expect(await screen.findByRole('alert')).toHaveTextContent('The history could not be read.')
  })
})

describe('historySeries', () => {
  const two = (first: Partial<ReturnType<typeof historyPoint>>, second: Partial<ReturnType<typeof historyPoint>>) =>
    wellHistory({ points: [historyPoint('2026-12-07', first), historyPoint('2026-12-07', { completionId: 'comp-2', ...second })] })

  it('adds completions together', () => {
    const [oil, water, gas] = historySeries(two({ oil: 10, water: 1, gas: 2 }, { oil: 5.25, water: 1, gas: 3 }), false)
    expect(oil.points).toEqual([{ date: '2026-12-07', value: 15.25, open: false, note: undefined }])
    expect([oil.label, water.label, gas.label]).toEqual(['Oil, bbl/d', 'Water, bbl/d', 'Gas, MCF/d'])
    expect(gas.points[0].value).toBe(5)
  })

  it('has no figure for a day on which any completion has none', () => {
    const [oil, water] = historySeries(two({ oil: 10 }, { oil: null }), false)
    expect(oil.points[0].value).toBeNull()
    expect(water.points[0].value).toBe(33.2)
  })

  it('uses the net figures in net, and never the gross one', () => {
    const [oil] = historySeries(two({ oil: 10, netOil: 8 }, { oil: 5, netOil: null }), true)
    expect(oil.points[0].value).toBeNull()
    expect(oil.label).toBe('Net oil, bbl/d')
    expect(historySeries(two({ netOil: 8 }, { netOil: 2.5 }), true)[0].points[0].value).toBe(10.5)
  })

  it('has a gap for a day between the first and last that has no point', () => {
    const history = wellHistory({ points: [historyPoint('2026-12-04'), historyPoint('2026-12-07')] })
    expect(historySeries(history, false)[0].points.map((x) => [x.date, x.value])).toEqual([
      ['2026-12-04', 5.4],
      ['2026-12-05', null],
      ['2026-12-06', null],
      ['2026-12-07', 5.4],
    ])
  })

  it('has a gap for a month between the first and last that has no point', () => {
    const history = wellHistory({ monthly: true, points: [historyPoint('2025-11-01'), historyPoint('2026-02-01')] })
    expect(historySeries(history, false)[0].points.map((x) => [x.date, x.value])).toEqual([
      ['2025-11-01', 5.4],
      ['2025-12-01', null],
      ['2026-01-01', null],
      ['2026-02-01', 5.4],
    ])
  })

  it('marks a monthly point that rests on fewer days than the completion took part', () => {
    const history = wellHistory({ monthly: true, points: [historyPoint('2026-11-01', { oilDays: 12, waterDays: 30, gasDays: 30, days: 30 })] })
    const [oil, water] = historySeries(history, false)
    expect(oil.points[0]).toMatchObject({ open: true, note: 'rests on 12 of 30 days' })
    expect(water.points[0]).toMatchObject({ open: false, note: undefined })
  })
})

describe('targetSteps', () => {
  const target = (completionId: string, from: string, to: string | null, oil: number | null) => ({ id: `${completionId}-${from}`, completionId, from, to, oil, water: null, gas: null })

  it('is one span for each target, cut to the range', () => {
    const steps = targetSteps(wellHistory({ targets: [target('comp-1', '2026-01-01', '2026-10-31', 6), target('comp-1', '2026-11-01', null, 5)] }))
    expect(steps).toEqual([
      {
        key: 'oil-target',
        kind: 'oil',
        label: 'Oil target',
        spans: [
          { from: '2026-09-10', to: '2026-10-31', value: 6 },
          { from: '2026-11-01', to: '2026-12-08', value: 5 },
        ],
      },
    ])
  })

  it('adds the targets of several completions where they overlap', () => {
    const steps = targetSteps(wellHistory({ targets: [target('comp-1', '2026-01-01', null, 6), target('comp-2', '2026-11-01', null, 4)] }))
    expect(steps[0].spans).toEqual([
      { from: '2026-09-10', to: '2026-10-31', value: 6 },
      { from: '2026-11-01', to: '2026-12-08', value: 10 },
    ])
  })

  it('is nothing without targets', () => {
    expect(targetSteps(wellHistory())).toEqual([])
  })
})
