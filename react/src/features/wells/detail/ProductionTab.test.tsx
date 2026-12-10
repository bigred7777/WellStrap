import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { http, HttpResponse } from 'msw'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { WellDay, WellProduction } from '@/features/production/api'
import { wellDay, wellMonth, wellProduction } from '@/features/production/testData'
import { renderWithProviders } from '@/test/render'
import { server } from '@/test/server'
import { ProductionTab } from './ProductionTab'

const granted = { grantedPolicies: { 'WellStrap.Wells': true, 'WellStrap.Production': true }, route: '/wells/well-1/production' }
const cells = (row: HTMLElement) => within(row).getAllByRole('cell').map((x) => x.textContent)

function answer(data: WellProduction = wellProduction(), days: WellDay[] = []) {
  const asked: string[] = []
  server.use(
    http.get('*/api/app/production/well-1/for-well', () => HttpResponse.json(data)),
    http.get('*/api/app/production/well-1/well-month', ({ request }) => {
      asked.push(new URL(request.url).searchParams.get('Month')!)
      return HttpResponse.json({ items: days })
    }),
  )
  return asked
}

describe('ProductionTab', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] })
    vi.setSystemTime(new Date('2026-12-08T15:00:00Z'))
  })
  afterEach(() => vi.useRealTimers())

  it('lists months newest first with what was allocated and how many days that covers', async () => {
    const asked = answer()
    renderWithProviders(<ProductionTab />, granted)

    const rows = within(await screen.findByRole('region', { name: 'By month' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual([
      'Month', 'Battery', 'Oil (bbl)', 'Water (bbl)', 'Gas (MCF)', 'Days allocated', 'Days producing',
    ])
    // A month with days that could not be allocated says how many days its totals cover.
    expect(cells(rows[1])).toEqual(['December 2026', 'Mesa Verde Central', '31.84', '98.20', '66', '6 of 8', '8'])
    expect(within(rows[1]).getByText('6 of 8')).toHaveClass('text-amber-700')
    expect(cells(rows[2])).toEqual(['November 2026', 'Mesa Verde Central', '158.10', '481.25', '322', '30 of 30', '30'])
    expect(within(rows[2]).getByText('30 of 30')).not.toHaveClass('text-amber-700')
    expect(cells(rows[4])).toEqual(['September 2026', 'Cottonwood North, then Mesa Verde Central', '161.90', '502.77', '331', '21 of 21', '21'])
    // No month is opened until asked for.
    expect(asked).toEqual([])
  })

  it('opens a month into its days, with the test used, the share and why a day was not allocated', async () => {
    const asked = answer(wellProduction(), [
      wellDay('2026-12-08', { hoursDown: 5.5 }),
      wellDay('2026-12-04', { oil: null, water: null, gas: null, oilShare: null, oilStatus: 3, waterStatus: 3, gasStatus: 3 }),
      wellDay('2026-12-03', { oil: 0, water: 0, gas: 0, oilShare: 0, isProducing: false }),
      wellDay('2026-12-02', { batteryName: 'Cottonwood North', testDate: null, testOilRate: null, testWaterRate: null, testGasRate: null, oilShare: 1, oil: 9 }),
    ])
    renderWithProviders(<ProductionTab />, granted)

    await userEvent.click(await screen.findByRole('button', { name: 'December 2026' }))
    const table = await screen.findByRole('table', { name: 'Days of December 2026' })
    expect(asked).toEqual(['2026-12'])
    const rows = within(table).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent)).toEqual(['Day', 'Battery', 'Oil', 'Water', 'Gas', 'Down (h)', 'Test used', 'Share of oil'])
    expect(cells(rows[1])).toEqual(['Dec 8', 'Mesa Verde Central', '5.21', '16.10', '11', '5.5', 'Nov 21 · 5.10 / 15.30 / 10', '11.9%'])
    expect(cells(rows[2])).toEqual(['Dec 4', 'Mesa Verde Central', 'Not allocated: a well has no test', '', 'Nov 21 · 5.10 / 15.30 / 10', '—'])
    expect(cells(rows[3])).toEqual(['Dec 3', 'Mesa Verde Central', '0.00', '0.00', '0', '', 'Nov 21 · 5.10 / 15.30 / 10', 'not producing'])
    expect(cells(rows[4])).toEqual(['Dec 2', 'Cottonwood North', '9.00', '16.10', '11', '', 'none', '100.0%'])
    expect(screen.getByRole('button', { name: 'December 2026' })).toHaveAttribute('aria-expanded', 'true')

    // Opening another closes this one; clicking again closes it.
    await userEvent.click(screen.getByRole('button', { name: 'November 2026' }))
    await waitFor(() => expect(asked).toEqual(['2026-12', '2026-11']))
    expect(screen.queryByRole('table', { name: 'Days of December 2026' })).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'November 2026' }))
    await waitFor(() => expect(screen.queryByRole('table', { name: /Days of/ })).not.toBeInTheDocument())
  })

  it('shows completions separately when the well has more than one', async () => {
    answer(
      wellProduction({
        completions: [
          { completionId: 'comp-1', name: 'Mesa Verde Unit # 1 · Lower zone' },
          { completionId: 'comp-2', name: 'Mesa Verde Unit # 1 · Upper zone' },
        ],
        months: [wellMonth('2026-12', { oil: 30, water: 10, gas: 5 }), wellMonth('2026-12', { completionId: 'comp-2', oil: 12.5, water: 1, gas: 2, days: 8, daysAllocated: 8, daysProducing: 8 })],
        recent: [
          { date: '2026-12-08', completionId: 'comp-1', oil: 4, water: 1, gas: 1, hoursDown: 0 },
          { date: '2026-12-08', completionId: 'comp-2', oil: 2.5, water: 1, gas: 1, hoursDown: 0 },
        ],
      }),
      [wellDay('2026-12-08'), wellDay('2026-12-08', { completionId: 'comp-2', oil: 2.5 })],
    )
    renderWithProviders(<ProductionTab />, granted)

    const rows = within(await screen.findByRole('region', { name: 'By month' })).getAllByRole('row')
    expect(within(rows[0]).getAllByRole('columnheader').map((x) => x.textContent).slice(0, 3)).toEqual(['Month', 'Completion', 'Battery'])
    expect(cells(rows[1]).slice(0, 4)).toEqual(['December 2026', 'Lower zone', 'Mesa Verde Central', '30.00'])
    expect(cells(rows[2]).slice(0, 4)).toEqual(['', 'Upper zone', 'Mesa Verde Central', '12.50'])
    // The chart adds the completions up: the well made 6.5 that day.
    expect(screen.getByRole('img', { name: /Dec 8: 6\.50/ })).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'December 2026' }))
    const days = within(await screen.findByRole('table', { name: 'Days of December 2026' })).getAllByRole('row')
    expect(cells(days[1]).slice(0, 3)).toEqual(['Dec 8', 'Lower zone', 'Mesa Verde Central'])
    expect(cells(days[2]).slice(0, 3)).toEqual(['', 'Upper zone', 'Mesa Verde Central'])
  })

  it('draws the last ninety days, leaving a gap where a day was not allocated, a product at a time', async () => {
    answer()
    renderWithProviders(<ProductionTab />, granted)

    const chart = await screen.findByRole('img', { name: /Allocated oil per day/ })
    // The text alternative carries the figures: from, to, highest, and the days left out.
    expect(chart).toHaveAccessibleName('Allocated oil per day, Dec 5 to Dec 8. Highest 5.44 bbl on Dec 5. Dec 8: 5.21 bbl. 1 day not allocated.')
    expect(chart.querySelectorAll('[data-point]')).toHaveLength(3)
    expect(chart.querySelectorAll('[data-gap]')).toHaveLength(1)

    await userEvent.click(screen.getByRole('button', { name: 'Gas' }))
    expect(screen.getByRole('img', { name: /Allocated gas per day/ })).toHaveAccessibleName(
      'Allocated gas per day, Dec 5 to Dec 8. Highest 11 MCF on Dec 5. Dec 8: 11 MCF. 1 day not allocated.',
    )
    expect(screen.getByRole('button', { name: 'Gas' })).toHaveAttribute('aria-pressed', 'true')
  })

  it('says when the well has no production yet', async () => {
    answer(wellProduction({ months: [], recent: [] }))
    renderWithProviders(<ProductionTab />, granted)
    expect(await screen.findByText(/Nothing has been allocated to this well yet\./)).toBeInTheDocument()
    expect(screen.queryByRole('img')).not.toBeInTheDocument()
  })

  it('shows a failure to open a month beside it', async () => {
    answer()
    server.use(http.get('*/api/app/production/well-1/well-month', () => HttpResponse.json({ error: { message: 'The server is busy.' } }, { status: 500 })))
    renderWithProviders(<ProductionTab />, granted)
    await userEvent.click(await screen.findByRole('button', { name: 'November 2026' }))
    expect(await screen.findByText('The server is busy.')).toBeInTheDocument()
  })
})
